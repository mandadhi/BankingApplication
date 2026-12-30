namespace Banking.Platform.Identity.Persistence;

/// <summary>
/// Email and password sign-in for the bank's own identity service. Holds only a salted PBKDF2 hash
/// (ASP.NET Core <c>PasswordHasher</c>); never the password. One credential per subject.
/// </summary>
public sealed class UserCredential
{
    private UserCredential()
    {
    }

    public Guid Id { get; private set; }

    public string SubjectId { get; private set; } = string.Empty;

    /// <summary>Lower-case, trimmed.</summary>
    public string Email { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    /// <summary>The platform role issued in tokens.</summary>
    public string Role { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? LockedUntilUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? LastSignInAtUtc { get; private set; }

    public string DisplayName => $"{FirstName} {LastName}".Trim();

    public static UserCredential Create(string subjectId, string email, string firstName, string lastName, string role, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        SubjectId = subjectId,
        Email = NormalizeEmail(email),
        FirstName = firstName.Trim(),
        LastName = lastName.Trim(),
        Role = role,
        IsActive = true,
        CreatedAtUtc = nowUtc,
    };

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void SetPasswordHash(string hash) => PasswordHash = hash;

    public bool IsLockedOut(DateTimeOffset nowUtc) => LockedUntilUtc is { } until && until > nowUtc;

    public void RecordFailure(int maxAttempts, TimeSpan lockout, DateTimeOffset nowUtc)
    {
        FailedAttempts++;
        if (FailedAttempts >= maxAttempts)
        {
            LockedUntilUtc = nowUtc + lockout;
            FailedAttempts = 0;
        }
    }

    public void RecordSuccess(DateTimeOffset nowUtc)
    {
        FailedAttempts = 0;
        LockedUntilUtc = null;
        LastSignInAtUtc = nowUtc;
    }
}
