using Banking.BuildingBlocks.Application.Modules;
using Banking.Platform.Identity.Persistence;
using Banking.Platform.Identity.SignIn;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Banking.Platform.Identity.Seeding;

/// <summary>
/// Development only: creates access profiles for the developer identities listed in
/// <c>Identity:DevelopmentProfiles</c>, and email/password sign-ins for those that list an email (password:
/// <c>Identity:DevelopmentPassword</c>). Tokens can also be minted with <c>dev-jwt.py</c>.
/// </summary>
public sealed class DevelopmentIdentitySeeder(IdentityAccessDbContext db, IConfiguration configuration, TimeProvider time) : IDevelopmentDataSeeder
{
    public int Order => 0;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var profiles = configuration.GetSection("Identity:DevelopmentProfiles").Get<List<DevelopmentProfile>>() ?? [];
        foreach (var seed in profiles.Where(p => !string.IsNullOrWhiteSpace(p.SubjectId)))
        {
            if (!await db.UserAccessProfiles.AnyAsync(p => p.SubjectId == seed.SubjectId, cancellationToken))
            {
                db.UserAccessProfiles.Add(UserAccessProfile.Create(seed.SubjectId, seed.CustomerId, seed.BranchCodes, time.GetUtcNow()));
            }

            var password = configuration["Identity:DevelopmentPassword"];
            if (string.IsNullOrWhiteSpace(seed.Email) || string.IsNullOrWhiteSpace(seed.Role) || string.IsNullOrWhiteSpace(password)
                || await db.UserCredentials.AnyAsync(c => c.SubjectId == seed.SubjectId, cancellationToken))
            {
                continue;
            }

            var credential = UserCredential.Create(seed.SubjectId, seed.Email, seed.FirstName, seed.LastName, seed.Role, time.GetUtcNow());
            credential.SetPasswordHash(LocalSignInService.HashPassword(credential, password));
            db.UserCredentials.Add(credential);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Mutable for configuration binding: empty arrays and omitted values must bind to defaults.</summary>
    internal sealed class DevelopmentProfile
    {
        public string SubjectId { get; set; } = string.Empty;

        public Guid? CustomerId { get; set; }

        public List<string> BranchCodes { get; set; } = [];

        public string? Email { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string? Role { get; set; }
    }
}
