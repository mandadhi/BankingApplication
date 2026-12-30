using System.Security.Cryptography;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Domain.Ledger;

namespace Banking.Modules.TransactionManagement.Domain.Transactions;

/// <summary>
/// One money movement and its ledger entries. Completing it posts a balanced set of entries and updates the customer
/// balances in the same step; a failed transaction has no entries. Status changes only through these methods.
/// </summary>
public sealed class FinancialTransaction : AggregateRoot<Guid>
{
    public const int MaxDescriptionLength = 140;
    public const int MaxFailureReasonLength = 300;

    // No I, L, O or U: references are read out over the phone.
    private const string ReferenceAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private readonly List<LedgerEntry> _entries = [];

    private FinancialTransaction()
    {
    }

    private FinancialTransaction(Guid id)
        : base(id)
    {
    }

    public string Reference { get; private set; } = string.Empty;

    public TransactionType Type { get; private set; }

    public TransactionStatus Status { get; private set; }

    public TransactionChannel Channel { get; private set; }

    public Guid? SourceAccountId { get; private set; }

    public Guid? SourceCustomerId { get; private set; }

    public string? SourceAccountMasked { get; private set; }

    public string? SourceBranchCode { get; private set; }

    public Guid? DestinationAccountId { get; private set; }

    public Guid? DestinationCustomerId { get; private set; }

    public string? DestinationAccountMasked { get; private set; }

    public string? DestinationBranchCode { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public decimal DestinationAmount { get; private set; }

    public string DestinationCurrency { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string InitiatedBy { get; private set; } = string.Empty;

    public DateTimeOffset InitiatedAtUtc { get; private set; }

    /// <summary>When the transaction reached Completed or Failed.</summary>
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public string? FailureCode { get; private set; }

    public string? FailureReason { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public string? RequestHash { get; private set; }

    public Guid? ExternalId { get; private set; }

    public string? CorrelationId { get; private set; }

    public IReadOnlyCollection<LedgerEntry> Entries => _entries.AsReadOnly();

    /// <summary>
    /// Cash transactions and transfers between a customer's own accounts can be reversed. Payments made through Fund
    /// Transfer cannot: the money already belongs to someone else, or left the bank.
    /// </summary>
    public bool IsReversibleKind =>
        ExternalId is null && Type is (TransactionType.Deposit or TransactionType.Withdrawal or TransactionType.Transfer);

    public static FinancialTransaction Initiate(TransactionDraft draft, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        MoneyRules.Require(draft.Amount);
        MoneyRules.Require(draft.DestinationAmount);
        if (draft.Source is null && draft.Destination is null)
        {
            throw new DomainException("transaction.account_required", "A transaction needs at least one account.");
        }

        if (draft.Source is not null && draft.Source.AccountId == draft.Destination?.AccountId)
        {
            throw new DomainException(TransactionErrors.SameAccount, "Choose two different accounts.");
        }

        if ((draft.Source is { } s && s.Currency != draft.Currency) || (draft.Destination is { } d && d.Currency != draft.DestinationCurrency))
        {
            throw new DomainException(TransactionErrors.CurrencyMismatch, "The currency does not match the account's currency.");
        }

        var description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim();
        return new FinancialTransaction(Guid.CreateVersion7())
        {
            Reference = NewReference(nowUtc),
            Type = draft.Type,
            Status = TransactionStatus.Initiated,
            Channel = draft.Channel,
            SourceAccountId = draft.Source?.AccountId,
            SourceCustomerId = draft.Source?.CustomerId,
            SourceAccountMasked = draft.Source?.MaskedNumber,
            SourceBranchCode = draft.Source?.BranchCode,
            DestinationAccountId = draft.Destination?.AccountId,
            DestinationCustomerId = draft.Destination?.CustomerId,
            DestinationAccountMasked = draft.Destination?.MaskedNumber,
            DestinationBranchCode = draft.Destination?.BranchCode,
            Amount = draft.Amount,
            Currency = draft.Currency,
            DestinationAmount = draft.DestinationAmount,
            DestinationCurrency = draft.DestinationCurrency,
            Description = description?.Length > MaxDescriptionLength ? description[..MaxDescriptionLength] : description,
            InitiatedBy = Guard.NotNullOrWhiteSpace(draft.InitiatedBy, "transaction.actor_required", "The initiating user is required."),
            InitiatedAtUtc = nowUtc,
            IdempotencyKey = draft.Idempotency?.Key,
            RequestHash = draft.Idempotency?.RequestHash,
            ExternalId = draft.ExternalId,
            CorrelationId = draft.CorrelationId,
        };
    }

    public void StartProcessing() => MoveTo(TransactionStatus.Processing);

    /// <summary>Posts the lines and updates the customer balances. Throws, changing nothing, if any rule is broken.</summary>
    public void Complete(IReadOnlyList<PostingLine> lines, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        RequireTransition(TransactionStatus.Completed);
        PostingLine.EnsureBalanced(lines);
        EnsureFunds(lines);

        for (var i = 0; i < lines.Count; i++)
        {
            var balanceAfter = lines[i].CustomerAccount?.Apply(lines[i].Direction, lines[i].Amount, nowUtc);
            _entries.Add(new LedgerEntry(Id, i + 1, lines[i], balanceAfter, InitiatedBy, nowUtc));
        }

        Status = TransactionStatus.Completed;
        CompletedAtUtc = nowUtc;
        Raise(new TransactionCompletedDomainEvent(Id, Reference, Type, SourceAccountId, DestinationAccountId, Amount, Currency, nowUtc));
    }

    /// <summary>Records why a transaction was refused. No entries are posted and no balance changes.</summary>
    public void Fail(string code, string reason, DateTimeOffset nowUtc)
    {
        MoveTo(TransactionStatus.Failed);
        FailureCode = code;
        FailureReason = reason.Length > MaxFailureReasonLength ? reason[..MaxFailureReasonLength] : reason;
        CompletedAtUtc = nowUtc;
        Raise(new TransactionFailedDomainEvent(Id, Reference, Type, code, nowUtc));
    }

    /// <summary>
    /// Marks this transaction reversed by <paramref name="reversal"/>, which must already have posted the exact
    /// opposite of every entry. The original entries stay untouched.
    /// </summary>
    public TransactionReversal ReverseWith(FinancialTransaction reversal, string reason, string reversedBy, DateTimeOffset nowUtc)
    {
        var trimmed = Guard.NotNullOrWhiteSpace(reason, "transaction.reason_required", "A reason is required.").Trim();
        if (Status == TransactionStatus.Reversed)
        {
            throw new DomainException(TransactionErrors.AlreadyReversed, "This transaction has already been reversed.");
        }

        RequireTransition(TransactionStatus.Reversed);
        if (reversal.Status != TransactionStatus.Completed || !Compensates(reversal))
        {
            throw new DomainException(TransactionErrors.UnbalancedPosting, "A reversal must compensate every entry of the original transaction.");
        }

        Status = TransactionStatus.Reversed;
        Raise(new TransactionReversedDomainEvent(Id, Reference, reversal.Id, reversal.Reference, nowUtc));
        return new TransactionReversal(
            this, reversal, trimmed.Length > TransactionReversal.MaxReasonLength ? trimmed[..TransactionReversal.MaxReasonLength] : trimmed, reversedBy, nowUtc);
    }

    /// <summary>Checks that an employee may reverse this transaction: kind, state and four-eyes.</summary>
    public void EnsureReversibleBy(string actor)
    {
        if (Status == TransactionStatus.Reversed)
        {
            throw new DomainException(TransactionErrors.AlreadyReversed, "This transaction has already been reversed.");
        }

        if (!IsReversibleKind || Status != TransactionStatus.Completed)
        {
            throw new DomainException(
                TransactionErrors.NotReversible,
                "Only completed cash transactions and transfers between a customer's own accounts can be reversed.");
        }

        if (string.Equals(actor, InitiatedBy, StringComparison.Ordinal))
        {
            throw new DomainException(TransactionErrors.MakerCheckerViolation, "A transaction must be reversed by someone other than the person who made it.");
        }
    }

    private static void EnsureFunds(IReadOnlyList<PostingLine> lines)
    {
        var insufficient = lines
            .Where(l => l.CustomerAccount is not null)
            .GroupBy(l => l.CustomerAccount!)
            .Any(g => g.Key.AvailableBalance + g.Sum(l => l.Direction == EntryDirection.Credit ? l.Amount : -l.Amount) < 0m);
        if (insufficient)
        {
            throw new DomainException(TransactionErrors.InsufficientFunds, "The account does not have enough funds for this transaction.");
        }
    }

    private static string NewReference(DateTimeOffset nowUtc) =>
        $"TXN{nowUtc:yyMMdd}{RandomNumberGenerator.GetString(ReferenceAlphabet, 10)}";

    private bool Compensates(FinancialTransaction reversal)
    {
        static IEnumerable<(Guid, string, decimal)> Net(IEnumerable<LedgerEntry> entries, int sign) =>
            entries.Select(e => (e.LedgerAccountId, e.Currency, sign * e.SignedAmount)).Order();

        return Net(_entries, 1).SequenceEqual(Net(reversal._entries, -1));
    }

    private void MoveTo(TransactionStatus to)
    {
        RequireTransition(to);
        Status = to;
    }

    private void RequireTransition(TransactionStatus to)
    {
        if (!TransactionStatusRules.CanTransition(Status, to))
        {
            throw new DomainException(TransactionErrors.InvalidStatusTransition, $"A transaction cannot move from {Status} to {to}.");
        }
    }
}
