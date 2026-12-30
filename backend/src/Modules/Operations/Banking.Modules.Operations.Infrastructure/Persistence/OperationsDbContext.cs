using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Modules.Operations.Domain.Tasks;
using Banking.Modules.Operations.Domain.Workforce;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.Operations.Infrastructure.Persistence;

/// <summary>Owns the <c>operations</c> schema: branches, employees, tasks and targets.</summary>
public sealed class OperationsDbContext(DbContextOptions<OperationsDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "operations";

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<WorkTask> Tasks => Set<WorkTask>();

    public DbSet<BranchTarget> BranchTargets => Set<BranchTarget>();

    protected override string Schema => SchemaName;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OperationsDbContext).Assembly);
    }
}

public sealed class OperationsDbContextFactory : Banking.Platform.Persistence.DesignTimeDbContextFactoryBase<OperationsDbContext>
{
    protected override string Schema => OperationsDbContext.SchemaName;

    protected override OperationsDbContext Create(DbContextOptions<OperationsDbContext> options) => new(options);
}
