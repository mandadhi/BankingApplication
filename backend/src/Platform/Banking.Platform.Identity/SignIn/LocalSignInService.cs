using System.Net.Mail;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Platform.Identity.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Banking.Platform.Identity.SignIn;

public sealed record SessionDto(string AccessToken, DateTimeOffset ExpiresAtUtc, string SubjectId, string DisplayName, string Role);

public sealed record SignUpRequest(string? FirstName, string? LastName, string? Email, string? Password);

/// <summary>Outcome of a sign-in or sign-up: a session, or an error the API maps to a problem response.</summary>
public sealed record SignInResult(SessionDto? Session, int Status, string? Code, string? Message, IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static SignInResult Ok(SessionDto session) => new(session, 200, null, null);

    public static SignInResult Fail(int status, string code, string message) => new(null, status, code, message);
}

/// <summary>Signing key and token parameters of the bank's own sign-in. Null key: local sign-in is off.</summary>
public sealed record LocalTokenParameters(string Issuer, string Audience, SymmetricSecurityKey Key);

public sealed partial class LocalSignInService(
    IdentityAccessDbContext db,
    LocalTokenParameters tokens,
    IBankSettings settings,
    IAuditTrail audit,
    ICorrelationContext correlation,
    TimeProvider time)
{
    public const int PasswordMinLength = 10;
    private static readonly PasswordHasher<UserCredential> Hasher = new();

    // Verified against when the email is unknown, so both failures take the same time.
    private static readonly string DummyHash = Hasher.HashPassword(null!, "timing-equalizer-password-1");

    public async Task<SignInResult> SignInAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var normalized = UserCredential.NormalizeEmail(email ?? string.Empty);
        var credential = normalized.Length == 0 ? null : await db.UserCredentials.SingleOrDefaultAsync(c => c.Email == normalized, cancellationToken);
        if (credential is null || string.IsNullOrEmpty(password))
        {
            Hasher.VerifyHashedPassword(null!, DummyHash, password ?? string.Empty);
            await AuditAsync("SignIn", AuditOutcome.Failed, credential?.SubjectId, "invalid_credentials", cancellationToken);
            return InvalidCredentials();
        }

        if (credential.IsLockedOut(now))
        {
            await AuditAsync("SignIn", AuditOutcome.Denied, credential.SubjectId, "locked_out", cancellationToken);
            var minutes = Math.Max(1, (int)Math.Ceiling((credential.LockedUntilUtc!.Value - now).TotalMinutes));
            return SignInResult.Fail(423, "auth.locked_out", $"Too many wrong passwords. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.");
        }

        var verification = Hasher.VerifyHashedPassword(credential, credential.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            credential.RecordFailure(
                await settings.GetIntegerAsync(SignInSettings.MaxFailedAttempts, cancellationToken),
                TimeSpan.FromMinutes(await settings.GetIntegerAsync(SignInSettings.LockoutMinutes, cancellationToken)),
                now);
            await db.SaveChangesAsync(cancellationToken);
            await AuditAsync("SignIn", AuditOutcome.Failed, credential.SubjectId, "invalid_credentials", cancellationToken);
            return InvalidCredentials();
        }

        if (!credential.IsActive || !await db.UserAccessProfiles.AnyAsync(p => p.SubjectId == credential.SubjectId && p.IsActive, cancellationToken))
        {
            await AuditAsync("SignIn", AuditOutcome.Denied, credential.SubjectId, "disabled", cancellationToken);
            return SignInResult.Fail(403, "auth.disabled", "This sign-in has been disabled. Contact the bank.");
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            credential.SetPasswordHash(Hasher.HashPassword(credential, password));
        }

        credential.RecordSuccess(now);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync("SignIn", AuditOutcome.Succeeded, credential.SubjectId, null, cancellationToken);
        return SignInResult.Ok(await IssueAsync(credential, cancellationToken));
    }

    public async Task<SignInResult> SignUpAsync(SignUpRequest request, CancellationToken cancellationToken)
    {
        if (!await settings.GetBooleanAsync(SignInSettings.SelfSignupEnabled, cancellationToken))
        {
            return SignInResult.Fail(403, "auth.signup_closed", "Online sign-up is closed right now. Visit a branch to open an account.");
        }

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return new SignInResult(null, 400, "validation_failed", "One or more fields are invalid.", errors);
        }

        var email = UserCredential.NormalizeEmail(request.Email!);
        if (await db.UserCredentials.AnyAsync(c => c.Email == email, cancellationToken))
        {
            return SignInResult.Fail(409, "auth.email_taken", "An account with this email already exists. Sign in instead.");
        }

        var now = time.GetUtcNow();
        var subject = $"cust-{Guid.NewGuid():N}";
        db.UserAccessProfiles.Add(UserAccessProfile.Create(subject, Guid.NewGuid(), [], now));
        var credential = UserCredential.Create(subject, email, request.FirstName!, request.LastName!, PlatformRoles.Customer, now);
        credential.SetPasswordHash(Hasher.HashPassword(credential, request.Password!));
        credential.RecordSuccess(now);
        db.UserCredentials.Add(credential);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two sign-ups racing for the same email: the unique index decides.
            return SignInResult.Fail(409, "auth.email_taken", "An account with this email already exists. Sign in instead.");
        }

        await AuditAsync("SignUp", AuditOutcome.Succeeded, subject, null, cancellationToken);
        var session = await IssueAsync(credential, cancellationToken);
        return new SignInResult(session, 201, null, null);
    }

    /// <summary>Hashes a password for seeding and administration.</summary>
    public static string HashPassword(UserCredential credential, string password) => Hasher.HashPassword(credential, password);

    internal static Dictionary<string, string[]> Validate(SignUpRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Add(string field, string message) => errors[field] = [message];

        if (string.IsNullOrWhiteSpace(request.FirstName) || request.FirstName.Trim().Length > 60)
        {
            Add("firstName", "Enter your first name (up to 60 characters).");
        }

        if (string.IsNullOrWhiteSpace(request.LastName) || request.LastName.Trim().Length > 60)
        {
            Add("lastName", "Enter your last name (up to 60 characters).");
        }

        var email = request.Email?.Trim() ?? string.Empty;
        if (email.Length is 0 or > 254 || !MailAddress.TryCreate(email, out var address) || address.Address != email || !email.Contains('.', StringComparison.Ordinal))
        {
            Add("email", "Enter a valid email address.");
        }

        var password = request.Password ?? string.Empty;
        var local = email.Split('@')[0];
        if (password.Length < PasswordMinLength || password.Length > 128)
        {
            Add("password", $"Use {PasswordMinLength} to 128 characters.");
        }
        else if (!Letter().IsMatch(password) || !Digit().IsMatch(password))
        {
            Add("password", "Use at least one letter and one digit.");
        }
        else if (local.Length >= 3 && password.Contains(local, StringComparison.OrdinalIgnoreCase))
        {
            Add("password", "Don't use your email address in your password.");
        }

        return errors;
    }

    private async Task<SessionDto> IssueAsync(UserCredential credential, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var expires = now.AddHours(await settings.GetIntegerAsync(SignInSettings.SessionHours, cancellationToken));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = tokens.Issuer,
            Audience = tokens.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(tokens.Key, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", credential.SubjectId),
                new Claim("role", credential.Role),
                new Claim("name", credential.DisplayName),
                new Claim("given_name", credential.FirstName),
                new Claim("family_name", credential.LastName),
                new Claim("email", credential.Email),
                new Claim("jti", Guid.NewGuid().ToString("N")),
            ]),
        };
        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new SessionDto(token, expires, credential.SubjectId, credential.DisplayName, credential.Role);
    }

    private static SignInResult InvalidCredentials() =>
        SignInResult.Fail(401, "auth.invalid_credentials", "The email or password is incorrect.");

    private Task AuditAsync(string action, AuditOutcome outcome, string? subject, string? reason, CancellationToken cancellationToken) =>
        audit.RecordAsync(new AuditRecord(action, "Identity", outcome, subject, subject, correlation.CorrelationId, time.GetUtcNow(), reason), cancellationToken);

    [GeneratedRegex("[A-Za-z]")]
    private static partial Regex Letter();

    [GeneratedRegex("[0-9]")]
    private static partial Regex Digit();
}
