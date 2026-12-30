using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.Abstractions;

/// <summary>Write side of the ledger. Use inside <see cref="ITransactionUnitOfWork.ExecuteAsync{T}"/>.</summary>
public interface ITransactionStore
{
    /// <summary>
    /// Loads the customer ledger accounts, opening missing ones, and holds an update lock on each until the database
    /// transaction ends. Locks are always taken in the same order, so two transfers cannot deadlock each other.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, LedgerAccount>> LockAccountsAsync(IEnumerable<AccountParty> parties, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    Task<FinancialTransaction?> GetAsync(Guid transactionId, CancellationToken cancellationToken);

    Task<FinancialTransaction?> FindByIdempotencyKeyAsync(string initiatedBy, string key, CancellationToken cancellationToken);

    Task<FinancialTransaction?> FindByExternalIdAsync(Guid externalId, TransactionType type, CancellationToken cancellationToken);

    Task<TransactionLimit?> GetLimitAsync(TransactionType type, string currency, CancellationToken cancellationToken);

    /// <summary>Completed amount counted against an account's daily limit since an instant. Reversed transactions do not count.</summary>
    Task<decimal> SumUsedAsync(Guid accountId, TransactionType limitType, DateTimeOffset sinceUtc, CancellationToken cancellationToken);

    void Add(FinancialTransaction transaction);

    void Add(TransactionReversal reversal);

    void Add(TransactionAuditLog entry);
}

public interface ITransactionUnitOfWork
{
    /// <summary>
    /// Runs the work in one database transaction and commits it. The work may run again after a transient database
    /// failure, so it must load everything it changes.
    /// </summary>
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public enum TransactionSort
{
    Date = 1,
    Amount = 2,
    Reference = 3,
}

/// <summary>The caller's data scope, applied in SQL.</summary>
public sealed record TransactionScope(bool IsGlobal, Guid? CustomerId, IReadOnlyCollection<string> BranchCodes);

public sealed record TransactionListCriteria(
    TransactionScope Scope,
    TransactionType? Type,
    TransactionStatus? Status,
    Guid? AccountId,
    string? Reference,
    DateOnly? From,
    DateOnly? To,
    TransactionSort Sort,
    bool Descending,
    int Page,
    int PageSize,
    Guid? CustomerId = null);

public sealed record DailyFlow(DateOnly Date, string Currency, EntryDirection Direction, int Count, decimal Amount);

public sealed record TransactionRecord(
    FinancialTransaction Transaction, TransactionReversal? Reversal, IReadOnlyList<TransactionAuditLog> AuditTrail);

/// <summary>Read side. Nothing returned here is tracked.</summary>
public interface ITransactionQueries
{
    /// <summary>One transaction with its entries, reversal link and audit trail.</summary>
    Task<TransactionRecord?> GetAsync(Guid transactionId, CancellationToken cancellationToken);

    Task<TransactionRecord?> GetByReferenceAsync(string reference, CancellationToken cancellationToken);

    Task<PagedResult<FinancialTransaction>> ListAsync(TransactionListCriteria criteria, CancellationToken cancellationToken);

    Task<TransactionSummaryDto> SummarizeAsync(TransactionScope scope, Guid? customerId, Guid? accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>
    /// Money into (credits) and out of (debits) the customer accounts in scope, per UTC day and currency. Read from the
    /// ledger, so it agrees with statements. Opening balances are left out.
    /// </summary>
    Task<IReadOnlyList<DailyFlow>> ListDailyFlowAsync(TransactionScope scope, Guid? customerId, Guid? accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<IReadOnlyList<TransactionLimit>> ListLimitsAsync(CancellationToken cancellationToken);

    Task<AccountBalanceSnapshot?> GetBalanceAsync(Guid accountId, CancellationToken cancellationToken);

    Task<StatementPage> ListStatementAsync(Guid accountId, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, int>> CountByBranchAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
}
