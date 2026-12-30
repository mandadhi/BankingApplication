using System.Reflection;
using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.Operations.Application;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Infrastructure.Persistence;
using Banking.Modules.Operations.Infrastructure.Persistence.Repositories;
using Banking.Modules.Operations.Infrastructure.Seeding;
using Banking.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.Modules.Operations.Infrastructure;

/// <summary>Composition entry point of the Operations module (workforce, tasks, targets, insights).</summary>
public sealed class OperationsModule : IModule
{
    public string Name => "Operations";

    public IReadOnlyCollection<Assembly> ApplicationAssemblies { get; } = [typeof(Application.DependencyInjection).Assembly];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOperationsApplication();

        // Operations raises no integration events, so its context has no outbox interceptor or processor.
        services.AddModuleDbContext<OperationsDbContext>(configuration, OperationsDbContext.SchemaName);

        services.AddScoped<IWorkTaskRepository, WorkTaskRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IBranchTargetRepository, BranchTargetRepository>();
        services.AddScoped<IOperationsUnitOfWork, OperationsUnitOfWork>();
        services.AddScoped<IOperationsQueries, OperationsQueries>();

        if (environment.IsDevelopment())
        {
            services.AddScoped<IDevelopmentDataSeeder, DevelopmentOperationsSeeder>();
        }
    }
}
