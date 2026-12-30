using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Domain.Notifications;
using Banking.Modules.CustomerManagement.Infrastructure.Documents;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.CustomerManagement.Infrastructure.Persistence;

/// <summary>Owns the <c>customer</c> schema.</summary>
public sealed class CustomerManagementDbContext(DbContextOptions<CustomerManagementDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "customer";

    public const string CustomerNumberSequence = "CustomerNumberSequence";

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<CustomerApplication> Applications => Set<CustomerApplication>();

    public DbSet<CustomerDocument> Documents => Set<CustomerDocument>();

    internal DbSet<CustomerDocumentContent> DocumentContents => Set<CustomerDocumentContent>();

    public DbSet<CustomerKycRecord> KycRecords => Set<CustomerKycRecord>();

    public DbSet<CustomerRelationship> Relationships => Set<CustomerRelationship>();

    public DbSet<CustomerNotification> Notifications => Set<CustomerNotification>();

    public DbSet<CustomerAuditLog> AuditLogs => Set<CustomerAuditLog>();

    protected override string Schema => SchemaName;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasSequence<int>(CustomerNumberSequence).StartsAt(1).HasMax(99_999_999);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomerManagementDbContext).Assembly);
    }
}

public sealed class CustomerManagementDbContextFactory : Banking.Platform.Persistence.DesignTimeDbContextFactoryBase<CustomerManagementDbContext>
{
    protected override string Schema => CustomerManagementDbContext.SchemaName;

    protected override CustomerManagementDbContext Create(DbContextOptions<CustomerManagementDbContext> options) => new(options);
}
