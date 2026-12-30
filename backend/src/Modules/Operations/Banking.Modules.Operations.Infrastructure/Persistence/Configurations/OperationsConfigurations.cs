using Banking.Modules.Operations.Domain.Tasks;
using Banking.Modules.Operations.Domain.Workforce;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.Operations.Infrastructure.Persistence.Configurations;

internal sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("Code").HasMaxLength(10).IsUnicode(false).ValueGeneratedNever();
        builder.Property(b => b.Name).HasMaxLength(100).IsRequired();
        builder.Property(b => b.City).HasMaxLength(100).IsRequired();

        // Reference data, versioned through migrations (same approach as account types).
        builder.HasData(
            new Branch("BR001", "Main Street Branch", "Springfield"),
            new Branch("BR002", "Riverside Branch", "Riverton"));
    }
}

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("SubjectId").HasMaxLength(200).ValueGeneratedNever();
        builder.Property(e => e.FullName).HasMaxLength(150).IsRequired();
        builder.Property(e => e.Email).HasMaxLength(254).IsRequired();
        builder.Property(e => e.Role).HasMaxLength(30).IsUnicode(false).IsRequired();
        builder.Property(e => e.JobTitle).HasMaxLength(100).IsRequired();
        builder.Property(e => e.BranchCode).HasMaxLength(10).IsUnicode(false);
        builder.Property(e => e.ManagerSubjectId).HasMaxLength(200);
        builder.HasOne<Branch>().WithMany().HasForeignKey(e => e.BranchCode).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.BranchCode, e.IsActive });
    }
}

internal sealed class WorkTaskConfiguration : IEntityTypeConfiguration<WorkTask>
{
    public void Configure(EntityTypeBuilder<WorkTask> builder)
    {
        builder.ToTable("Tasks", t =>
        {
            t.HasCheckConstraint("CK_Tasks_Status", "[Status] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_Tasks_Type", "[Type] BETWEEN 1 AND 3");
            t.HasCheckConstraint("CK_Tasks_Priority", "[Priority] BETWEEN 1 AND 3");
            t.HasCheckConstraint("CK_Tasks_Assignee", "[Status] IN (1, 5) OR [AssigneeSubjectId] IS NOT NULL");
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Type).HasConversion<byte>();
        builder.Property(t => t.Priority).HasConversion<byte>();
        builder.Property(t => t.Status).HasConversion<byte>();
        builder.Property(t => t.Title).HasMaxLength(WorkTask.MaxTitleLength).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(WorkTask.MaxDescriptionLength);
        builder.Property(t => t.BranchCode).HasMaxLength(10).IsUnicode(false).IsRequired();
        builder.Property(t => t.AssigneeSubjectId).HasMaxLength(200);
        builder.Property(t => t.CreatedBy).HasMaxLength(200).IsRequired();
        builder.Property(t => t.CompletedBy).HasMaxLength(200);
        builder.Property(t => t.CompletionNote).HasMaxLength(500);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.HasOne<Branch>().WithMany().HasForeignKey(t => t.BranchCode).OnDelete(DeleteBehavior.Restrict);

        // One system task per business resource: makes event handling idempotent at the database level too.
        builder.HasIndex(t => new { t.Type, t.RelatedResourceId }).IsUnique().HasFilter("[RelatedResourceId] IS NOT NULL");
        builder.HasIndex(t => new { t.BranchCode, t.Status });
        builder.HasIndex(t => new { t.AssigneeSubjectId, t.Status });
        builder.HasIndex(t => new { t.CompletedAtUtc, t.CompletedBy });
        builder.Ignore(t => t.IsClosed);
        builder.Ignore(t => t.DomainEvents);
    }
}

internal sealed class BranchTargetConfiguration : IEntityTypeConfiguration<BranchTarget>
{
    public void Configure(EntityTypeBuilder<BranchTarget> builder)
    {
        builder.ToTable("BranchTargets", t =>
        {
            t.HasCheckConstraint("CK_BranchTargets_NewAccounts", "[NewAccountsTarget] >= 0");
            t.HasCheckConstraint("CK_BranchTargets_Transactions", "[TransactionsTarget] >= 0");
        });
        builder.HasKey(t => new { t.BranchCode, t.Month });
        builder.Property(t => t.BranchCode).HasMaxLength(10).IsUnicode(false);
        builder.Property(t => t.Month).HasMaxLength(7).IsFixedLength().IsUnicode(false);
        builder.Property(t => t.UpdatedBy).HasMaxLength(200).IsRequired();
        builder.HasOne<Branch>().WithMany().HasForeignKey(t => t.BranchCode).OnDelete(DeleteBehavior.Restrict);
    }
}
