using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Contracts.Services;
using Banking.Modules.FundTransfer.Domain.Banks;
using Banking.Modules.FundTransfer.Domain.Fx;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Banking.Modules.TransactionManagement.Contracts.Services;

namespace Banking.Modules.FundTransfer.Application.Abstractions;

/// <summary>
/// Moves money through Transaction Management, which owns the ledger and every balance. A posting joins the database
/// transaction opened by <see cref="IFundTransferUnitOfWork.ExecuteAsync{T}"/>.
/// </summary>
public interface IMoneyLedger
{
    Task<LedgerPostingReceipt> PostAsync(LedgerPostingRequest request, CancellationToken cancellationToken);
}

public interface ITransferRepository
{
    Task<Transfer?> GetByIdAsync(Guid transferId, CancellationToken cancellationToken);

    void Add(Transfer transfer);

    /// <summary>Amount waiting for review since <paramref name="sinceUtc"/>: promised, but not in the ledger yet.</summary>
    Task<decimal> SumPendingReviewSinceAsync(Guid sourceAccountId, DateTimeOffset sinceUtc, CancellationToken cancellationToken);

    /// <summary>Identifiers of interbank transfers in Processing since before <paramref name="processingBeforeUtc"/>, oldest first.</summary>
    Task<IReadOnlyList<Guid>> ListDueForClearingAsync(DateTimeOffset processingBeforeUtc, int max, CancellationToken cancellationToken);
}

/// <summary>Commits ledger postings, transfers and outbox rows in one transaction; concurrency failures become 409.</summary>
public interface IFundTransferUnitOfWork
{
    /// <summary>
    /// Runs the work in one database transaction, shared with ledger postings, and commits it. The work may run again
    /// after a transient database failure, so it must load everything it changes.
    /// </summary>
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Who can see a transfer, besides global roles.</summary>
public sealed record TransferVisibility(Guid SourceCustomerId, Guid? DestinationCustomerId, string BranchCode, string? DestinationBranchCode);

public sealed record TransferListCriteria(
    bool ScopeIsGlobal,
    Guid? ScopeCustomerId,
    IReadOnlyCollection<string> ScopeBranchCodes,
    string? Status,
    string? Type,
    Guid? AccountId,
    int Page,
    int PageSize);

public interface ITransferQueries
{
    Task<(TransferDto Transfer, TransferVisibility Visibility)?> GetAsync(Guid transferId, CancellationToken cancellationToken);

    Task<PagedResult<TransferDto>> ListAsync(TransferListCriteria criteria, CancellationToken cancellationToken);

    Task<bool> HasUnsettledAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Transfer figures only; the per-branch transaction counts come from Transaction Management.</summary>
    Task<TransferStatistics> GetStatisticsAsync(DateTimeOffset monthStartUtc, DateTimeOffset dayStartUtc, CancellationToken cancellationToken);
}

/// <summary>Settles interbank transfers that the clearing network has processed. Run by a background worker.</summary>
public interface IInterbankClearingProcessor
{
    Task<int> SettleDueAsync(CancellationToken cancellationToken);
}

public interface IExchangeRateRepository
{
    Task<IReadOnlyList<ExchangeRate>> ListAsync(CancellationToken cancellationToken);

    Task<ExchangeRate?> GetAsync(string currency, CancellationToken cancellationToken);

    void Add(ExchangeRate rate);
}

public interface IPartnerBankRepository
{
    Task<IReadOnlyList<PartnerBank>> ListAsync(bool enabledOnly, CancellationToken cancellationToken);

    Task<PartnerBank?> GetAsync(string code, CancellationToken cancellationToken);

    void Add(PartnerBank bank);
}
