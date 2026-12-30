using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Contracts;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Domain.Tasks;

namespace Banking.Modules.Operations.Application.IntegrationEvents;

/// <summary>
/// Opens and closes branch tasks from business events, so the work queue and the manager's team board follow the
/// real workflow without anyone updating them by hand. Every handler is idempotent (at-least-once delivery).
/// </summary>
internal sealed class TaskAutomation(
    IWorkTaskRepository tasks,
    IEmployeeRepository employees,
    IOperationsUnitOfWork unitOfWork,
    ICustomerModuleApi customers,
    IBankSettings settings)
    : IIntegrationEventHandler<AccountCreatedIntegrationEvent>,
      IIntegrationEventHandler<AccountActivatedIntegrationEvent>,
      IIntegrationEventHandler<AccountRejectedIntegrationEvent>,
      IIntegrationEventHandler<TransferSubmittedForReviewIntegrationEvent>,
      IIntegrationEventHandler<TransferReviewedIntegrationEvent>
{
    public async Task HandleAsync(AccountCreatedIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (await tasks.FindByResourceAsync(WorkTaskType.AccountApproval, e.AccountId, cancellationToken) is not null)
        {
            return;
        }

        var customer = await customers.GetCustomerAsync(e.CustomerId, cancellationToken);
        tasks.Add(WorkTask.CreateSystem(
            WorkTaskType.AccountApproval,
            $"Review {e.AccountTypeCode.ToLowerInvariant()} account application",
            $"{customer?.FullName ?? "A customer"} applied for a {e.AccountTypeCode.ToLowerInvariant()} account in {e.Currency}. Check their details and approve or decline.",
            e.BranchCode,
            WorkTaskPriority.Normal,
            e.AccountId,
            e.OccurredOnUtc.AddHours(await settings.GetIntegerAsync(OperationsSettings.AccountApprovalDueHours, cancellationToken)),
            e.OccurredOnUtc));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task HandleAsync(AccountActivatedIntegrationEvent e, CancellationToken cancellationToken) =>
        CloseAsync(WorkTaskType.AccountApproval, e.AccountId, e.ActedBy, "Application approved", e.OccurredOnUtc, cancellationToken);

    public Task HandleAsync(AccountRejectedIntegrationEvent e, CancellationToken cancellationToken) =>
        CloseAsync(WorkTaskType.AccountApproval, e.AccountId, e.ActedBy, "Application declined", e.OccurredOnUtc, cancellationToken);

    public async Task HandleAsync(TransferSubmittedForReviewIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (await tasks.FindByResourceAsync(WorkTaskType.TransferReview, e.TransferId, cancellationToken) is not null)
        {
            return;
        }

        tasks.Add(WorkTask.CreateSystem(
            WorkTaskType.TransferReview,
            $"Review {(e.Type == "Interbank" ? "interbank" : "internal")} transfer {e.Reference}",
            $"High-value transfer of {e.Amount:N2} {e.Currency} is waiting for review. Verify it with the customer, then approve or reject.",
            e.BranchCode,
            WorkTaskPriority.High,
            e.TransferId,
            e.OccurredOnUtc.AddHours(await settings.GetIntegerAsync(OperationsSettings.TransferReviewDueHours, cancellationToken)),
            e.OccurredOnUtc));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task HandleAsync(TransferReviewedIntegrationEvent e, CancellationToken cancellationToken) =>
        CloseAsync(WorkTaskType.TransferReview, e.TransferId, e.ReviewedBy, e.Approved ? "Transfer approved" : "Transfer rejected", e.OccurredOnUtc, cancellationToken);

    private async Task CloseAsync(WorkTaskType type, Guid resourceId, string? actedBy, string note, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var task = await tasks.FindByResourceAsync(type, resourceId, cancellationToken);
        if (task is null || task.IsClosed)
        {
            return;
        }

        var actor = actedBy ?? WorkTask.SystemActor;
        task.Complete(actor, note, at);
        (await employees.GetAsync(actor, cancellationToken))?.RecordActivity(at);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
