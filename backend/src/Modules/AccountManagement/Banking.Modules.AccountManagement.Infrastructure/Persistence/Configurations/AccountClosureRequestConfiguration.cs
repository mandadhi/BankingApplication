using Banking.Modules.AccountManagement.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Configurations;

internal sealed class AccountClosureRequestConfiguration : IEntityTypeConfiguration<AccountClosureRequest>
{
    public void Configure(EntityTypeBuilder<AccountClosureRequest> builder)
    {
        builder.ToTable("AccountClosureRequests", t =>
        {
            t.HasCheckConstraint("CK_AccountClosureRequests_Status", "[Status] BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_AccountClosureRequests_Decision", "([Status] = 1 AND [DecidedAtUtc] IS NULL) OR ([Status] <> 1 AND [DecidedAtUtc] IS NOT NULL AND [DecidedBy] IS NOT NULL)");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.AccountId).HasConversion(Converters.AccountId);
        builder.Property(r => r.Status).HasConversion<byte>();
        builder.Property(r => r.Reason).HasMaxLength(BankAccount.MaxReasonLength).IsRequired();
        builder.Property(r => r.RequestedBy).HasMaxLength(BankAccount.MaxActorLength).IsRequired();
        builder.Property(r => r.DecidedBy).HasMaxLength(BankAccount.MaxActorLength);
        builder.Property(r => r.DecisionReason).HasMaxLength(BankAccount.MaxReasonLength);
        builder.HasIndex(r => new { r.AccountId, r.RequestedAtUtc });

        // The database itself allows one pending request per account; this is also the managers' queue.
        builder.HasIndex(r => r.AccountId).IsUnique().HasFilter("[Status] = 1").HasDatabaseName("UX_AccountClosureRequests_Pending");
    }
}
