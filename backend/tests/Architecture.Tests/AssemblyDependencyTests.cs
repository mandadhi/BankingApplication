using System.Reflection;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Infrastructure;
using MediatR;
using NetArchTest.Rules;
using Shouldly;

namespace Architecture.Tests;

/// <summary>Rules on compiled assemblies and types.</summary>
public sealed class AssemblyDependencyTests
{
    private static readonly Assembly[] ModuleAssemblies = LoadModuleAssemblies();

    private static readonly string[] InfrastructureNamespaces =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Data.SqlClient",
        "System.Data.SqlClient",
    ];

    private static Assembly[] LoadModuleAssemblies()
    {
        // Every module's Infrastructure and Presentation assembly is referenced by the host; load them and everything
        // they reference inside Banking.Modules.* (Application, Domain, Contracts of every module).
        Assembly[] roots =
        [
            typeof(AccountManagementModule).Assembly,
            typeof(Banking.Modules.AccountManagement.Presentation.AccountManagementPresentation).Assembly,
            typeof(Banking.Modules.CustomerManagement.Infrastructure.CustomerManagementModule).Assembly,
            typeof(Banking.Modules.CustomerManagement.Presentation.CustomerManagementPresentation).Assembly,
            typeof(Banking.Modules.TransactionManagement.Infrastructure.TransactionManagementModule).Assembly,
            typeof(Banking.Modules.TransactionManagement.Presentation.TransactionManagementPresentation).Assembly,
            typeof(Banking.Modules.FundTransfer.Infrastructure.FundTransferModule).Assembly,
            typeof(Banking.Modules.FundTransfer.Presentation.FundTransferPresentation).Assembly,
            typeof(Banking.Modules.Operations.Infrastructure.OperationsModule).Assembly,
            typeof(Banking.Modules.Operations.Presentation.OperationsPresentation).Assembly,
        ];

        var loaded = new Dictionary<string, Assembly>(StringComparer.Ordinal);
        var pending = new Stack<Assembly>(roots);
        while (pending.Count > 0)
        {
            var assembly = pending.Pop();
            if (!loaded.TryAdd(assembly.GetName().Name!, assembly))
            {
                continue;
            }

            foreach (var reference in assembly.GetReferencedAssemblies().Where(n => n.Name!.StartsWith("Banking.Modules.", StringComparison.Ordinal)))
            {
                pending.Push(Assembly.Load(reference));
            }
        }

        return [.. loaded.Values];
    }

    private static IEnumerable<Assembly> Layer(string layer) =>
        ModuleAssemblies.Where(a => a.GetName().Name!.EndsWith("." + layer, StringComparison.Ordinal));

    public static TheoryData<string> DomainAssemblies() =>
        new(Layer("Domain").Select(a => a.GetName().Name!).Append("Banking.BuildingBlocks.Domain"));

    [Theory]
    [MemberData(nameof(DomainAssemblies))]
    public void Domain_HasNoInfrastructureOrDispatcherDependencies(string assemblyName)
    {
        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .ShouldNot()
            .HaveDependencyOnAny([.. InfrastructureNamespaces, "MediatR", "FluentValidation", "Banking.Platform"])
            .GetResult();

        result.FailingTypeNames.ShouldBeNull();
    }

    [Fact]
    public void Application_HasNoInfrastructureDependencies()
    {
        foreach (var assembly in Layer("Application").Append(typeof(RequiresPermissionAttribute).Assembly))
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny([.. InfrastructureNamespaces, "Banking.Platform"])
                .GetResult();
            result.FailingTypeNames.ShouldBeNull($"{assembly.GetName().Name} depends on infrastructure");
        }
    }

    [Fact]
    public void Contracts_DependOnlyOnBuildingBlocksContracts()
    {
        foreach (var assembly in Layer("Contracts"))
        {
            assembly.GetReferencedAssemblies()
                .Select(r => r.Name!)
                .Where(n => n.StartsWith("Banking.", StringComparison.Ordinal))
                .ShouldBeSubsetOf(["Banking.BuildingBlocks.Contracts"]);
        }
    }

    [Fact]
    public void EveryModuleRequest_DeclaresItsPermission()
    {
        var undeclared = Layer("Application")
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false } && t.GetInterfaces().Any(i => i == typeof(IBaseRequest)))
            .Where(t => t.GetCustomAttribute<RequiresPermissionAttribute>() is null)
            .Select(t => t.FullName)
            .ToList();

        undeclared.ShouldBeEmpty("every MediatR request must carry [RequiresPermission]");
    }

    [Fact]
    public void Handlers_AreInternalAndSealed()
    {
        var exposed = Layer("Application")
            .SelectMany(a => a.GetTypes())
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)))
            .Where(t => t.IsPublic || !t.IsSealed)
            .Select(t => t.FullName)
            .ToList();

        exposed.ShouldBeEmpty("handlers are module internals; other code dispatches through MediatR");
    }

    [Fact]
    public void Repositories_AreNotPublic()
    {
        var exposed = Layer("Infrastructure")
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsPublic && (t.Name.EndsWith("Repository", StringComparison.Ordinal) || t.Name.EndsWith("UnitOfWork", StringComparison.Ordinal)))
            .Select(t => t.FullName)
            .ToList();

        exposed.ShouldBeEmpty("a module's repositories must not be reachable from other modules");
    }
}
