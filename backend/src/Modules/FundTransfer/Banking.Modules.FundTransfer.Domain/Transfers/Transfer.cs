using System.Security.Cryptography;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.FundTransfer.Domain.Fx;

namespace Banking.Modules.FundTransfer.Domain.Transfers;

/// <summary>
/// A request to move money out of a customer's account: to another account in this bank (internal) or to another
/// bank through the clearing network (interbank). Lifecycle:
/// PendingReview → Processing | Rejected; Processing → Completed | Returned | Failed. PendingReview → Failed when
/// funds are no longer available at approval time.
/// </summary>
public sealed class Transfer : AggregateRoot<Guid>
{
    public const int MaxRemarksLength = 140;
    public const int MaxReasonLength = 500;

    private Transfer()
    {
    }

    private Transfer(Guid id)
        : base(id)
    {
    }

    public string Reference { get; private set; } = string.Empty;

    public TransferType Type { get; private set; }

    public TransferStatus Status { get; private set; }

    public Guid SourceAccountId { get; private set; }

    public Guid SourceCustomerId { get; private set; }

    public string SourceAccountMasked { get; private set; } = string.Empty;

    /// <summary>Branch of the source account: its employees review the transfer.</summary>
    public string BranchCode { get; private set; } = string.Empty;

    public Guid? DestinationAccountId { get; private set; }

    public Guid? DestinationCustomerId { get; private set; }

    public string? DestinationBranchCode { get; private set; }

    public string DestinationAccountMasked { get; private set; } = string.Empty;

    public string? BeneficiaryName { get; private set; }

    public string? BeneficiaryAccountNumber { get; private set; }

    public string? BankCode { get; private set; }

    public string? BankName { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    /// <summary>What the beneficiary receives: equal to <see cref="Amount"/> unless the transfer converts currency.</summary>
    public decimal DestinationAmount { get; private set; }

    public string DestinationCurrency { get; private set; } = string.Empty;

    /// <summary>Source-to-destination rate applied (after margin); 1 for same-currency transfers.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    public bool IsCrossCurrency => DestinationCurrency != Currency;

    public string? Remarks { get; private set; }

    public string InitiatedBy { get; private set; } = string.Empty;

    public DateTimeOffset InitiatedAtUtc { get; private set; }

    public string? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAtUtc { get; private set; }

    public DateTimeOffset? ProcessingStartedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public string? FailureReason { get; private set; }

    public static Transfer CreateInternal(
        TransferSource source,
        Guid destinationAccountId,
        Guid destinationCustomerId,
        string destinationBranchCode,
        string destinationAccountMasked,
        string? beneficiaryDisplayName,
        CurrencyConversion conversion,
        string? remarks,
        bool requiresReview,
        string initiatedBy,
        DateTimeOffset nowUtc)
    {
        if (destinationAccountId == source.AccountId)
        {
            throw new DomainException(TransferErrors.SameAccount, "Choose a different account to send money to.");
        }

        var transfer = Create(TransferType.Internal, source, conversion, remarks, initiatedBy, nowUtc);
        transfer.DestinationAccountId = destinationAccountId;
        transfer.DestinationCustomerId = destinationCustomerId;
        transfer.DestinationBranchCode = destinationBranchCode;
        transfer.DestinationAccountMasked = destinationAccountMasked;
        transfer.BeneficiaryName = beneficiaryDisplayName;
        transfer.Submit(requiresReview, nowUtc);
        return transfer;
    }

    public static Transfer CreateInterbank(
        TransferSource source,
        string beneficiaryName,
        string beneficiaryAccountNumber,
        string bankCode,
        string bankName,
        CurrencyConversion conversion,
        string? remarks,
        bool requiresReview,
        string initiatedBy,
        DateTimeOffset nowUtc)
    {
        var transfer = Create(TransferType.Interbank, source, conversion, remarks, initiatedBy, nowUtc);
        transfer.BeneficiaryName = Guard.NotNullOrWhiteSpace(beneficiaryName, TransferErrors.BeneficiaryNotFound, "Beneficiary name is required.").Trim();
        transfer.BeneficiaryAccountNumber = Guard.NotNullOrWhiteSpace(beneficiaryAccountNumber, TransferErrors.BeneficiaryNotFound, "Beneficiary account number is required.").Trim();
        transfer.BankCode = bankCode;
        transfer.BankName = bankName;
        transfer.DestinationAccountMasked = Mask(transfer.BeneficiaryAccountNumber);
        transfer.Submit(requiresReview, nowUtc);
        return transfer;
    }

    /// <summary>An employee approves a transfer under review. The reviewer must not be the initiator.</summary>
    public void Approve(string reviewedBy, DateTimeOffset nowUtc)
    {
        EnsureReviewer(reviewedBy);
        Require(TransferStatus.PendingReview, TransferStatus.Processing);
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = nowUtc;
        Status = TransferStatus.Processing;
        ProcessingStartedAtUtc = nowUtc;
        Raise(new TransferReviewedDomainEvent(Id, true, reviewedBy, nowUtc) { Transfer = Facts });
    }

    public void Reject(string reviewedBy, string reason, DateTimeOffset nowUtc)
    {
        EnsureReviewer(reviewedBy);
        Require(TransferStatus.PendingReview, TransferStatus.Rejected);
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = nowUtc;
        FailureReason = RequireReason(reason);
        Status = TransferStatus.Rejected;
        Raise(new TransferReviewedDomainEvent(Id, false, reviewedBy, nowUtc) { Transfer = Facts });
    }

    public void Complete(DateTimeOffset nowUtc)
    {
        Require(TransferStatus.Processing, TransferStatus.Completed);
        Status = TransferStatus.Completed;
        CompletedAtUtc = nowUtc;
        Raise(new TransferCompletedDomainEvent(Id, Type, nowUtc) { Transfer = Facts, WasReviewed = ReviewedBy is not null });
    }

    /// <summary>The receiving bank sent the money back. The caller credits the source account.</summary>
    public void Return(string reason, DateTimeOffset nowUtc)
    {
        if (Type != TransferType.Interbank)
        {
            throw new DomainException(TransferErrors.InvalidStatusTransition, "Only interbank transfers can be returned.");
        }

        Require(TransferStatus.Processing, TransferStatus.Returned);
        Status = TransferStatus.Returned;
        FailureReason = RequireReason(reason);
        CompletedAtUtc = nowUtc;
        Raise(new TransferReturnedDomainEvent(Id, FailureReason, nowUtc) { Transfer = Facts });
    }

    /// <summary>The transfer could not be executed (for example funds were spent while it waited for review).</summary>
    public void Fail(string reason, DateTimeOffset nowUtc)
    {
        if (Status is not (TransferStatus.PendingReview or TransferStatus.Processing))
        {
            throw new DomainException(TransferErrors.InvalidStatusTransition, $"A {Status} transfer cannot fail.");
        }

        Status = TransferStatus.Failed;
        FailureReason = RequireReason(reason);
        CompletedAtUtc = nowUtc;
        Raise(new TransferFailedDomainEvent(Id, FailureReason, nowUtc) { Transfer = Facts });
    }

    public static string Mask(string accountNumber) =>
        accountNumber.Length <= 4 ? accountNumber : new string('*', accountNumber.Length - 4) + accountNumber[^4..];

    private static Transfer Create(TransferType type, TransferSource source, CurrencyConversion conversion, string? remarks, string initiatedBy, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        if (conversion.FromCurrency != source.Currency)
        {
            throw new DomainException(TransferErrors.CurrencyMismatch, "The conversion must start from the source account's currency.");
        }

        var trimmed = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        if (trimmed?.Length > MaxRemarksLength)
        {
            throw new DomainException("transfer.remarks_too_long", $"Remarks must be at most {MaxRemarksLength} characters.");
        }

        return new Transfer(Guid.CreateVersion7())
        {
            Reference = NewReference(nowUtc),
            Type = type,
            SourceAccountId = source.AccountId,
            SourceCustomerId = source.CustomerId,
            SourceAccountMasked = source.MaskedAccountNumber,
            BranchCode = source.BranchCode,
            Currency = source.Currency,
            Amount = MoneyRules.RequirePositive(conversion.Amount),
            DestinationAmount = MoneyRules.RequirePositive(conversion.ConvertedAmount),
            DestinationCurrency = conversion.ToCurrency,
            ExchangeRate = conversion.Rate,
            Remarks = trimmed,
            InitiatedBy = Guard.NotNullOrWhiteSpace(initiatedBy, "transfer.actor_required", "The initiating user is required."),
            InitiatedAtUtc = nowUtc,
        };
    }

    private void Submit(bool requiresReview, DateTimeOffset nowUtc)
    {
        if (requiresReview)
        {
            Status = TransferStatus.PendingReview;
            Raise(new TransferSubmittedForReviewDomainEvent(Id, Reference, Type, Amount, Currency, BranchCode, nowUtc));
        }
        else
        {
            Status = TransferStatus.Processing;
            ProcessingStartedAtUtc = nowUtc;
        }
    }

    private TransferFacts Facts => new(SourceCustomerId, Reference, Amount, Currency);

    private void EnsureReviewer(string reviewer)
    {
        Guard.NotNullOrWhiteSpace(reviewer, "transfer.actor_required", "The reviewing user is required.");
        if (string.Equals(reviewer, InitiatedBy, StringComparison.Ordinal))
        {
            throw new DomainException(TransferErrors.MakerCheckerViolation, "A transfer must be reviewed by someone other than the person who sent it.");
        }
    }

    private void Require(TransferStatus from, TransferStatus to)
    {
        if (Status != from)
        {
            throw new DomainException(TransferErrors.InvalidStatusTransition, $"A transfer cannot move from {Status} to {to}.");
        }
    }

    private static string RequireReason(string reason)
    {
        Guard.NotNullOrWhiteSpace(reason, "transfer.reason_required", "A reason is required.");
        var trimmed = reason.Trim();
        return trimmed.Length > MaxReasonLength ? trimmed[..MaxReasonLength] : trimmed;
    }

    private static string NewReference(DateTimeOffset nowUtc) =>
        $"TRF{nowUtc:yyMMdd}{RandomNumberGenerator.GetInt32(0, 1_000_000):D6}";
}

/// <summary>Facts about the source account, checked by the application before a transfer is created.</summary>
public sealed record TransferSource(Guid AccountId, Guid CustomerId, string MaskedAccountNumber, string BranchCode, string Currency);

public enum TransferType
{
    Internal = 1,
    Interbank = 2,
}

/// <summary>Persisted values; never renumber.</summary>
public enum TransferStatus
{
    PendingReview = 1,
    Processing = 2,
    Completed = 3,
    Rejected = 4,
    Failed = 5,
    Returned = 6,
}

public sealed record TransferSubmittedForReviewDomainEvent(Guid TransferId, string Reference, TransferType Type, decimal Amount, string Currency, string BranchCode, DateTimeOffset OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

/// <summary>Whose transfer it is and how much, for telling the customer about it.</summary>
public sealed record TransferFacts(Guid CustomerId, string Reference, decimal Amount, string Currency);

public sealed record TransferReviewedDomainEvent(Guid TransferId, bool Approved, string ReviewedBy, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc)
{
    public required TransferFacts Transfer { get; init; }
}

public sealed record TransferCompletedDomainEvent(Guid TransferId, TransferType Type, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc)
{
    public required TransferFacts Transfer { get; init; }

    public bool WasReviewed { get; init; }
}

public sealed record TransferFailedDomainEvent(Guid TransferId, string Reason, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc)
{
    public required TransferFacts Transfer { get; init; }
}

public sealed record TransferReturnedDomainEvent(Guid TransferId, string Reason, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc)
{
    public required TransferFacts Transfer { get; init; }
}
