using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Platform.Identity.Persistence;

/// <summary>
/// Owns the <c>identity</c> schema: access profiles (data scope) and, for the bank's own sign-in, password credentials.
/// </summary>
public sealed class IdentityAccessDbContext(DbContextOptions<IdentityAccessDbContext> options) : DbContext(options)
{
    public const string Schema = "identity";

    public DbSet<UserAccessProfile> UserAccessProfiles => Set<UserAccessProfile>();

    public DbSet<UserCredential> UserCredentials => Set<UserCredential>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<UserAccessProfile>(profile =>
        {
            profile.ToTable("UserAccessProfiles");
            profile.HasKey(p => p.Id);
            profile.Property(p => p.Id).ValueGeneratedNever();
            profile.Property(p => p.SubjectId).HasMaxLength(200).IsRequired();
            profile.HasIndex(p => p.SubjectId).IsUnique();
            profile.HasIndex(p => p.CustomerId).HasFilter("[CustomerId] IS NOT NULL");
            profile.Property<byte[]>("RowVersion").IsRowVersion();
            profile.HasMany(p => p.BranchAssignments)
                .WithOne()
                .HasForeignKey(a => a.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);
            profile.Navigation(p => p.BranchAssignments).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<UserCredential>(credential =>
        {
            credential.ToTable("UserCredentials", t => t.HasCheckConstraint("CK_UserCredentials_FailedAttempts", "[FailedAttempts] >= 0"));
            credential.HasKey(c => c.Id);
            credential.Property(c => c.Id).ValueGeneratedNever();
            credential.Property(c => c.SubjectId).HasMaxLength(200).IsRequired();
            credential.HasIndex(c => c.SubjectId).IsUnique();
            credential.Property(c => c.Email).HasMaxLength(254).IsRequired();
            credential.HasIndex(c => c.Email).IsUnique();
            credential.Property(c => c.FirstName).HasMaxLength(60).IsRequired();
            credential.Property(c => c.LastName).HasMaxLength(60).IsRequired();
            credential.Property(c => c.Role).HasMaxLength(30).IsUnicode(false).IsRequired();
            credential.Property(c => c.PasswordHash).HasMaxLength(500).IsUnicode(false).IsRequired();
            credential.Property<byte[]>("RowVersion").IsRowVersion();
            credential.Ignore(c => c.DisplayName);
        });

        modelBuilder.Entity<UserBranchAssignment>(assignment =>
        {
            assignment.ToTable("UserBranchAssignments", t =>
                t.HasCheckConstraint("CK_UserBranchAssignments_BranchCode", "LEN([BranchCode]) BETWEEN 3 AND 10"));
            assignment.HasKey(a => new { a.ProfileId, a.BranchCode });
            assignment.Property(a => a.BranchCode).HasMaxLength(10).IsUnicode(false);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        PlatformConventions.Apply(configurationBuilder);
}

public sealed class IdentityAccessDbContextFactory : DesignTimeDbContextFactoryBase<IdentityAccessDbContext>
{
    protected override string Schema => IdentityAccessDbContext.Schema;

    protected override IdentityAccessDbContext Create(DbContextOptions<IdentityAccessDbContext> options) => new(options);
}
