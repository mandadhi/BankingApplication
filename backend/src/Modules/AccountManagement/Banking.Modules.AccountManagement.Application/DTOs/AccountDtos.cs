using Banking.BuildingBlocks.Application.Auditing;

namespace Banking.Modules.AccountManagement.Application.DTOs;

/// <summary>List item. Carries only the masked account number.</summary>
public sealed record AccountSummaryDto(
    Guid AccountId,
    string MaskedAccountNumber,
    Guid CustomerId,
    string AccountTypeCode,
    string Currency,
    string BranchCode,
    string Status,
    DateTimeOffset RequestedAtUtc);

/// <summary>Single account view for an authorized caller, including the full account number and its history.</summary>
public sealed record AccountDetailsDto(
    Guid AccountId,
    string AccountNumber,
    Guid CustomerId,
    string AccountTypeCode,
    string Currency,
    string BranchCode,
    string Status,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? ActivatedAtUtc,
    DateTimeOffset? ClosedAtUtc,
    IReadOnlyList<AccountStatusHistoryDto> StatusHistory)
{
    /// <summary>Subject id of whoever requested the account (the customer, or the staff member who opened it).</summary>
    public string? RequestedBy { get; init; }

    /// <summary>The latest request to close the account, if there ever was one.</summary>
    public ClosureRequestDto? ClosureRequest { get; init; }
}

public sealed record ClosureRequestDto(string Status, string Reason, DateTimeOffset RequestedAtUtc, DateTimeOffset? DecidedAtUtc, string? DecisionReason);

/// <summary>One account waiting for a manager's closure decision.</summary>
public sealed record ClosureQueueItemDto(
    Guid AccountId,
    string MaskedAccountNumber,
    Guid CustomerId,
    string AccountTypeCode,
    string Currency,
    string BranchCode,
    string Reason,
    DateTimeOffset RequestedAtUtc);

public sealed record AccountStatusHistoryDto(string? FromStatus, string ToStatus, string? Reason, string ChangedBy, DateTimeOffset ChangedAtUtc);

public sealed record AccountBalanceDto(Guid AccountId, decimal LedgerBalance, decimal AvailableBalance, string Currency, DateTimeOffset AsOfUtc, string Source);

public sealed record CreateAccountResult(Guid AccountId, string MaskedAccountNumber, string Status) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

public sealed record AccountTypeDto(string Code, string Name, string Category);
