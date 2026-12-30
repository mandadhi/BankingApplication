using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.BuildingBlocks.Application.Modules;

/// <summary>
/// Entry point a business module exposes to the host. The host discovers nothing by scanning: modules are listed
/// explicitly in the host's module catalogue, so adding a module is a reviewed, one-line change.
/// </summary>
public interface IModule
{
    /// <summary>Stable module name, also used as configuration section <c>Modules:{Name}</c>.</summary>
    string Name { get; }

    /// <summary>Assemblies containing the module's MediatR handlers.</summary>
    IReadOnlyCollection<Assembly> ApplicationAssemblies { get; }

    /// <summary>Registers the module's application and infrastructure services.</summary>
    void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment);
}

/// <summary>Seeds development-only synthetic data for a module. Never registered outside Development.</summary>
public interface IDevelopmentDataSeeder
{
    int Order { get; }

    Task SeedAsync(CancellationToken cancellationToken);
}
