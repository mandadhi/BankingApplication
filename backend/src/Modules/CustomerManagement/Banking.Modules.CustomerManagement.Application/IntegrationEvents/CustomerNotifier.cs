using System.Globalization;
using Banking.BuildingBlocks.Contracts;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Domain.Notifications;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;

namespace Banking.Modules.CustomerManagement.Application.IntegrationEvents;

/// <summary>
/// Tells customers what the bank decided about their accounts and transfers. Idempotent per event. Results the customer
/// saw on screen at once are left out.
/// </summary>
internal sealed class CustomerNotifier(
    ICustomerRepository customers, ICustomerNotificationStore store, IAccountModuleApi accounts, ICustomerManagementUnitOfWork unitOfWork, TimeProvider time)
    : IIntegrationEventHandler<AccountActivatedIntegrationEvent>,
      IIntegrationEventHandler<AccountRejectedIntegrationEvent>,
      IIntegrationEventHandler<AccountClosedIntegrationEvent>,
      IIntegrationEventHandler<AccountClosureDeclinedIntegrationEvent>,
      IIntegrationEventHandler<TransferCompletedIntegrationEvent>,
      IIntegrationEventHandler<TransferReviewedIntegrationEvent>,
      IIntegrationEventHandler<TransferFailedIntegrationEvent>,
      IIntegrationEventHandler<TransferReturnedIntegrationEvent>
{
    public Task HandleAsync(AccountActivatedIntegrationEvent e, CancellationToken cancellationToken) =>
        AccountAsync(e, e.CustomerId, e.AccountId, NotificationKind.AccountOpened, cancellationToken);

    public Task HandleAsync(AccountRejectedIntegrationEvent e, CancellationToken cancellationToken) =>
        AccountAsync(e, e.CustomerId, e.AccountId, NotificationKind.AccountDeclined, cancellationToken);

    public Task HandleAsync(AccountClosedIntegrationEvent e, CancellationToken cancellationToken) =>
        AccountAsync(e, e.CustomerId, e.AccountId, NotificationKind.AccountClosed, cancellationToken);

    public Task HandleAsync(AccountClosureDeclinedIntegrationEvent e, CancellationToken cancellationToken) =>
        AccountAsync(e, e.CustomerId, e.AccountId, NotificationKind.ClosureDeclined, cancellationToken);

    public Task HandleAsync(TransferCompletedIntegrationEvent e, CancellationToken cancellationToken) =>
        e.WasDelayed ? TransferAsync(e, e.TransferId, e.Transfer, NotificationKind.TransferCompleted, cancellationToken) : Task.CompletedTask;

    /// <summary>An approval is reported by what follows from it: the transfer completes, fails or is returned.</summary>
    public Task HandleAsync(TransferReviewedIntegrationEvent e, CancellationToken cancellationToken) =>
        e.Approved ? Task.CompletedTask : TransferAsync(e, e.TransferId, e.Transfer, NotificationKind.TransferDeclined, cancellationToken);

    public Task HandleAsync(TransferFailedIntegrationEvent e, CancellationToken cancellationToken) =>
        TransferAsync(e, e.TransferId, e.Transfer, NotificationKind.TransferFailed, cancellationToken);

    public Task HandleAsync(TransferReturnedIntegrationEvent e, CancellationToken cancellationToken) =>
        TransferAsync(e, e.TransferId, e.Transfer, NotificationKind.TransferReturned, cancellationToken);

    private async Task AccountAsync(IntegrationEvent e, Guid customerId, Guid accountId, NotificationKind kind, CancellationToken cancellationToken)
    {
        var number = (await accounts.GetAccountStatusAsync(accountId, cancellationToken))?.MaskedAccountNumber;
        await NotifyAsync(e, customerId, accountId, kind, number?.Length > 4 ? number[^4..] : null, cancellationToken);
    }

    private Task TransferAsync(IntegrationEvent e, Guid transferId, TransferSummary? transfer, NotificationKind kind, CancellationToken cancellationToken) =>
        transfer is null
            ? Task.CompletedTask
            : NotifyAsync(e, transfer.CustomerId, transferId, kind, string.Create(CultureInfo.InvariantCulture, $"{transfer.Currency} {transfer.Amount:N2}"), cancellationToken);

    private async Task NotifyAsync(IntegrationEvent e, Guid customerId, Guid relatedId, NotificationKind kind, string? detail, CancellationToken cancellationToken)
    {
        // Accounts can exist for people without a profile here (seeded data); there is nobody to notify then.
        if (await customers.GetByIdAsync(customerId, cancellationToken) is null || await store.ExistsAsync(e.EventId, cancellationToken))
        {
            return;
        }

        store.Add(new CustomerNotification(e.EventId, customerId, kind, relatedId, detail, time.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
