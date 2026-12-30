using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.Services;

/// <summary>Posts on behalf of another module, inside that module's database transaction.</summary>
public interface ILedgerPostingService
{
    Task<LedgerPostingReceipt> PostAsync(LedgerPostingRequest request, CancellationToken cancellationToken);
}

internal sealed class LedgerPostingService(
    ITransactionStore store, TransactionProcessor processor, IAccountModuleApi accounts, ICorrelationContext correlation) : ILedgerPostingService
{
    public async Task<LedgerPostingReceipt> PostAsync(LedgerPostingRequest request, CancellationToken cancellationToken)
    {
        if (request.Kind == LedgerPostingKind.InterbankReturn)
        {
            var original = await store.FindByExternalIdAsync(
                    request.ExternalId ?? throw new ArgumentException("A return needs the identifier of the transfer it returns.", nameof(request)),
                    TransactionType.InterbankTransfer, cancellationToken)
                ?? throw new NotFoundException("Interbank transfer", request.ExternalId);
            var returned = await processor.ReverseAsync(
                original.Id, TransactionType.InterbankReturn, request.CreditText ?? "Returned by the receiving bank", request.Actor, correlation.CorrelationId, _ => { }, cancellationToken);
            return ToReceipt(returned);
        }

        var (type, channel) = request.Kind switch
        {
            LedgerPostingKind.CashDeposit => (TransactionType.Deposit, TransactionChannel.Branch),
            LedgerPostingKind.CashWithdrawal => (TransactionType.Withdrawal, TransactionChannel.Branch),
            LedgerPostingKind.InternalTransfer => (TransactionType.Transfer, TransactionChannel.Online),
            LedgerPostingKind.InterbankTransfer => (TransactionType.InterbankTransfer, TransactionChannel.Interbank),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Kind, "Unknown posting kind."),
        };
        var draft = new TransactionDraft(
            type, channel,
            await PartyAsync(request.SourceAccountId, cancellationToken),
            await PartyAsync(request.DestinationAccountId, cancellationToken),
            request.Amount, request.Currency, request.Description, request.Actor)
        {
            DestinationAmount = request.DestinationAmount,
            DestinationCurrency = request.DestinationCurrency,
            DebitText = request.DebitText,
            CreditText = request.CreditText,
            ExternalId = request.ExternalId,
            CorrelationId = correlation.CorrelationId,
        };
        var outcome = await processor.ProcessAsync(draft, RefusalMode.Throw, !request.LimitsAlreadyChecked, cancellationToken);
        return ToReceipt(outcome.Transaction);
    }

    private static LedgerPostingReceipt ToReceipt(FinancialTransaction t) => new(
        t.Id,
        t.Reference,
        [.. t.Entries.Where(e => e.BalanceAfter is not null).Select(e => new StatementEntry(
            e.Id, e.LedgerAccountId, StatementKinds.For(t.Type, e.Direction), e.SignedAmount, e.Currency, e.BalanceAfter!.Value, e.Description, t.ExternalId, e.PostedAtUtc))]);

    private async Task<AccountParty?> PartyAsync(Guid? accountId, CancellationToken cancellationToken) =>
        accountId is not { } id
            ? null
            : (await accounts.GetAccountStatusAsync(id, cancellationToken)
                ?? throw new DomainException(TransactionErrors.AccountNotActive, "The account does not exist.")).ToParty();
}
