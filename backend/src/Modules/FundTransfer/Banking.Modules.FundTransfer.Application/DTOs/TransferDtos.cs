using Banking.BuildingBlocks.Application.Auditing;

namespace Banking.Modules.FundTransfer.Application.DTOs;

public sealed record TransferDto(
    Guid TransferId,
    string Reference,
    string Type,
    string Status,
    Guid SourceAccountId,
    string SourceAccountMasked,
    Guid? DestinationAccountId,
    string DestinationAccountMasked,
    string? BeneficiaryName,
    string? BankCode,
    string? BankName,
    decimal Amount,
    string Currency,
    string? Remarks,
    string BranchCode,
    string InitiatedBy,
    DateTimeOffset InitiatedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? FailureReason,
    decimal DestinationAmount,
    string DestinationCurrency,
    decimal ExchangeRate) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TransferId.ToString();
}

public sealed record LedgerEntryDto(
    Guid EntryId,
    Guid AccountId,
    string Kind,
    decimal Amount,
    string Currency,
    decimal BalanceAfter,
    string Description,
    Guid? TransferId,
    DateTimeOffset PostedAtUtc) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

public sealed record PartnerBankDto(string Code, string Name);

public sealed record BeneficiaryLookupDto(string AccountNumberMasked, string HolderName, string Currency);

public sealed record PartnerBankAdminDto(string Code, string Name, bool IsEnabled) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => Code;
}

public sealed record FxRateDto(string Currency, decimal UnitsPerBase, string UpdatedBy, DateTimeOffset UpdatedAtUtc) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => Currency;
}

public sealed record FxRatesDto(string BaseCurrency, decimal SpreadPercent, bool Enabled, IReadOnlyList<FxRateDto> Rates);

public sealed record FxQuoteDto(string FromCurrency, string ToCurrency, decimal Amount, decimal MidRate, decimal Rate, decimal ConvertedAmount, decimal SpreadPercent, DateTimeOffset AsOfUtc);
