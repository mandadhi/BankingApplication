using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Microsoft.Extensions.Logging;

namespace Banking.Modules.TransactionManagement.Application.Services;

internal sealed record ProcessingOutcome(FinancialTransaction Transaction, bool Replayed);

/// <summary>What happens when a business rule refuses the transaction.</summary>
internal enum RefusalMode
{
    /// <summary>Keep a Failed transaction, so the refusal shows in the history and a retry gets the same answer.</summary>
    Record,

    /// <summary>Throw and write nothing: another module owns the record of the attempt.</summary>
    Throw,
}

/// <summary>
/// The single place money moves. Must run inside a database transaction. It locks the accounts first and checks
/// every rule afterwards, so the balance, limit and account status it decides on cannot be changed by another posting.
/// </summary>
internal sealed partial class TransactionProcessor(
    ITransactionStore store,
    ITransactionUnitOfWork unitOfWork,
    IAccountModuleApi accounts,
    TimeProvider time,
    ILogger<TransactionProcessor> logger)
{
    public async Task<ProcessingOutcome> ProcessAsync(TransactionDraft draft, RefusalMode refusal, bool enforceLimits, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var ledger = await store.LockAccountsAsync(draft.Parties, now, cancellationToken);

        if (draft.Idempotency is { } token
            && await store.FindByIdempotencyKeyAsync(draft.InitiatedBy, token.Key, cancellationToken) is { } earlier)
        {
            return earlier.RequestHash == token.RequestHash
                ? new ProcessingOutcome(earlier, Replayed: true)
                : throw new ConflictException(TransactionErrors.IdempotencyKeyReused, "This idempotency key was already used for a different request.");
        }

        var transaction = FinancialTransaction.Initiate(draft, now);
        transaction.StartProcessing();

        var source = draft.Source is null ? null : ledger[draft.Source.AccountId];
        var destination = draft.Destination is null ? null : ledger[draft.Destination.AccountId];
        if (await FindRefusalAsync(draft, source, enforceLimits, now, cancellationToken) is { } reason)
        {
            if (refusal == RefusalMode.Throw)
            {
                throw new DomainException(reason.Code, reason.Message);
            }

            transaction.Fail(reason.Code, reason.Message, now);
        }
        else
        {
            var (debitText, creditText) = StatementTexts(draft, transaction);
            transaction.Complete(PostingRules.For(transaction, source, destination, debitText, creditText), now);
        }

        Record(transaction, transaction.Status == TransactionStatus.Completed ? TransactionAuditAction.Completed : TransactionAuditAction.Failed, transaction.FailureCode, now);
        store.Add(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        LogProcessed(logger, transaction.Reference, transaction.Type, transaction.Status, transaction.FailureCode);
        return new ProcessingOutcome(transaction, Replayed: false);
    }

    /// <remarks>
    /// type: Reversal (by an employee) or InterbankReturn (by the receiving bank).
    /// guard: Extra checks on the original, run after its accounts are locked.
    /// </remarks>
    public async Task<FinancialTransaction> ReverseAsync(
        Guid originalId, TransactionType type, string reason, string actor, string? correlationId, Action<FinancialTransaction> guard, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var original = await store.GetAsync(originalId, cancellationToken) ?? throw new NotFoundException("Transaction", originalId);
        var from = Party(original.DestinationAccountId, original.DestinationCustomerId, original.DestinationBranchCode, original.DestinationAccountMasked, original.DestinationCurrency);
        var to = Party(original.SourceAccountId, original.SourceCustomerId, original.SourceBranchCode, original.SourceAccountMasked, original.Currency);
        var draft = new TransactionDraft(
            type,
            type == TransactionType.InterbankReturn ? TransactionChannel.Interbank : TransactionChannel.Branch,
            from, to, original.DestinationAmount, original.DestinationCurrency, $"Reversal of {original.Reference}", actor)
        {
            DestinationAmount = original.Amount,
            DestinationCurrency = original.Currency,
            ExternalId = original.ExternalId,
            CorrelationId = correlationId,
        };

        var ledger = await store.LockAccountsAsync(draft.Parties, now, cancellationToken);
        guard(original);
        if (type == TransactionType.Reversal)
        {
            // Money returned by another bank must always come back, even to an account frozen in the meantime.
            await RequireActiveAsync(draft, cancellationToken);
        }

        var text = type == TransactionType.InterbankReturn ? reason : $"Reversal of {original.Reference}";
        var reversal = FinancialTransaction.Initiate(draft, now);
        reversal.StartProcessing();
        reversal.Complete([.. original.Entries.OrderBy(e => e.LineNumber).Select(e => PostingLine.Compensate(e, ledger.GetValueOrDefault(e.LedgerAccountId), text))], now);
        store.Add(reversal);
        store.Add(original.ReverseWith(reversal, reason, actor, now));
        Record(reversal, TransactionAuditAction.Completed, $"Reverses {original.Reference}", now);
        store.Add(new TransactionAuditLog(TransactionAuditAction.Reversed, original.Id, original.Reference, actor, $"Reversed by {reversal.Reference}: {reason}", correlationId, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        LogReversed(logger, original.Reference, reversal.Reference);
        return reversal;
    }

    private static AccountParty? Party(Guid? id, Guid? customer, string? branch, string? masked, string currency) =>
        id is null ? null : new AccountParty(id.Value, customer!.Value, branch!, masked!, currency);

    private static (string Debit, string Credit) StatementTexts(TransactionDraft draft, FinancialTransaction t)
    {
        var (debit, credit) = t.Type switch
        {
            TransactionType.Deposit => (string.Empty, $"Cash deposit at {t.DestinationBranchCode}"),
            TransactionType.Withdrawal => ($"Cash withdrawal at {t.SourceBranchCode}", string.Empty),
            _ => ($"To {t.DestinationAccountMasked ?? "another bank"} · {t.Reference}", $"From {t.SourceAccountMasked} · {t.Reference}"),
        };
        return (draft.DebitText ?? t.Description ?? debit, draft.CreditText ?? t.Description ?? credit);
    }

    private async Task<(string Code, string Message)?> FindRefusalAsync(
        TransactionDraft draft, LedgerAccount? source, bool enforceLimits, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await AreActiveAsync(draft, cancellationToken))
        {
            return NotActive;
        }

        if (enforceLimits && TransactionLimit.TypeFor(draft.Type) is { } limitType)
        {
            var accountId = (draft.Source ?? draft.Destination)!.AccountId;
            var limit = await store.GetLimitAsync(limitType, draft.Currency, cancellationToken);
            var used = await store.SumUsedAsync(accountId, limitType, now.StartOfUtcDay(), cancellationToken);
            if (limit is null)
            {
                return (TransactionErrors.CurrencyMismatch, $"No limits are set for {draft.Currency}, so it cannot be used yet.");
            }

            if (limit.Check(draft.Amount, used) is { } broken)
            {
                return broken;
            }
        }

        return source is not null && source.AvailableBalance < draft.Amount
            ? (TransactionErrors.InsufficientFunds, "The account does not have enough funds for this transaction.")
            : null;
    }

    private static readonly (string Code, string Message) NotActive =
        (TransactionErrors.AccountNotActive, "Money can only be moved between active accounts.");

    private async Task RequireActiveAsync(TransactionDraft draft, CancellationToken cancellationToken)
    {
        if (!await AreActiveAsync(draft, cancellationToken))
        {
            throw new DomainException(NotActive.Code, NotActive.Message);
        }
    }

    /// <summary>Asks Account Management again now that the accounts are locked: the status may have changed while waiting.</summary>
    private async Task<bool> AreActiveAsync(TransactionDraft draft, CancellationToken cancellationToken)
    {
        foreach (var party in draft.Parties)
        {
            if (await accounts.GetAccountStatusAsync(party.AccountId, cancellationToken) is not { CanTransact: true })
            {
                return false;
            }
        }

        return true;
    }

    private void Record(FinancialTransaction t, TransactionAuditAction action, string? details, DateTimeOffset now) =>
        store.Add(new TransactionAuditLog(action, t.Id, t.Reference, t.InitiatedBy, details, t.CorrelationId, now));

    [LoggerMessage(Level = LogLevel.Information, Message = "Transaction {Reference} ({Type}) finished as {Status} {FailureCode}")]
    private static partial void LogProcessed(ILogger logger, string reference, TransactionType type, TransactionStatus status, string? failureCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Transaction {Reference} reversed by {ReversalReference}")]
    private static partial void LogReversed(ILogger logger, string reference, string reversalReference);
}

internal static class UtcDays
{
    public static DateTimeOffset StartOfUtcDay(this DateTimeOffset value) => new(value.UtcDateTime.Date, TimeSpan.Zero);
}
