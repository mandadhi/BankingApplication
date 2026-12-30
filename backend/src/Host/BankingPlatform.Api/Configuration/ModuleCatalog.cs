using System.Reflection;
using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.AccountManagement.Infrastructure;
using Banking.Modules.AccountManagement.Presentation;
using Banking.Modules.CustomerManagement.Infrastructure;
using Banking.Modules.CustomerManagement.Presentation;
using Banking.Modules.FundTransfer.Infrastructure;
using Banking.Modules.FundTransfer.Presentation;
using Banking.Modules.Operations.Infrastructure;
using Banking.Modules.Operations.Presentation;
using Banking.Modules.TransactionManagement.Infrastructure;
using Banking.Modules.TransactionManagement.Presentation;

namespace BankingPlatform.Api.Configuration;

/// <summary>
/// The explicit list of business modules hosted by this process. Registering a new module is a single reviewed
/// entry here (plus its project references). See docs/03-architecture/modular-monolith-design.md#adding-a-module.
/// </summary>
internal static class ModuleCatalog
{
    public static IReadOnlyList<ModuleDescriptor> All { get; } =
    [
        new(new CustomerManagementModule(), CustomerManagementPresentation.Assembly),
        new(new AccountManagementModule(), AccountManagementPresentation.Assembly),
        // Before Fund Transfer: its first migration imports the ledger that Fund Transfer used to own.
        new(new TransactionManagementModule(), TransactionManagementPresentation.Assembly),
        new(new FundTransferModule(), FundTransferPresentation.Assembly),
        new(new OperationsModule(), OperationsPresentation.Assembly),
    ];
}

/// <param name="Module">The module's composition entry point.</param>
/// <param name="PresentationAssembly">Assembly whose controllers are added as an MVC application part.</param>
internal sealed record ModuleDescriptor(IModule Module, Assembly PresentationAssembly);
