using System.Data;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.TransactionManagement.Infrastructure.Persistence.Repositories;

internal sealed class TransactionStore(TransactionManagementDbContext db) : ITransactionStore
{
    public async Task<IReadOnlyDictionary<Guid, LedgerAccount>> LockAccountsAsync(IEnumerable<AccountParty> parties, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Accounts can only be locked inside a database transaction.");
        }

        var locked = new Dictionary<Guid, LedgerAccount>();
        foreach (var party in parties.OrderBy(p => p.AccountId))
        {
            var account = await LockAsync(party.AccountId, cancellationToken);
            if (account is null)
            {
                await OpenAsync(party, nowUtc, cancellationToken);
                account = await LockAsync(party.AccountId, cancellationToken);
            }

            locked[party.AccountId] = account!;
        }

        return locked;
    }

    public Task<FinancialTransaction?> GetAsync(Guid transactionId, CancellationToken cancellationToken) =>
        db.Transactions.Include(t => t.Entries).SingleOrDefaultAsync(t => t.Id == transactionId, cancellationToken);

    public Task<FinancialTransaction?> FindByIdempotencyKeyAsync(string initiatedBy, string key, CancellationToken cancellationToken) =>
        db.Transactions.SingleOrDefaultAsync(t => t.InitiatedBy == initiatedBy && t.IdempotencyKey == key, cancellationToken);

    public Task<FinancialTransaction?> FindByExternalIdAsync(Guid externalId, TransactionType type, CancellationToken cancellationToken) =>
        db.Transactions.SingleOrDefaultAsync(t => t.ExternalId == externalId && t.Type == type, cancellationToken);

    public Task<TransactionLimit?> GetLimitAsync(TransactionType type, string currency, CancellationToken cancellationToken) =>
        db.Limits.SingleOrDefaultAsync(l => l.Type == type && l.Currency == currency, cancellationToken);

    public async Task<decimal> SumUsedAsync(Guid accountId, TransactionType limitType, DateTimeOffset sinceUtc, CancellationToken cancellationToken)
    {
        var completed = db.Transactions.Where(t => t.InitiatedAtUtc >= sinceUtc && t.Status == TransactionStatus.Completed);
        var counted = limitType switch
        {
            TransactionType.Deposit => completed.Where(t => t.DestinationAccountId == accountId && t.Type == TransactionType.Deposit),
            TransactionType.Withdrawal => completed.Where(t => t.SourceAccountId == accountId && t.Type == TransactionType.Withdrawal),
            _ => completed.Where(t => t.SourceAccountId == accountId && (t.Type == TransactionType.Transfer || t.Type == TransactionType.InterbankTransfer)),
        };
        return await counted.SumAsync(t => (decimal?)t.Amount, cancellationToken) ?? 0m;
    }

    public void Add(FinancialTransaction transaction) => db.Transactions.Add(transaction);

    public void Add(TransactionReversal reversal) => db.Reversals.Add(reversal);

    public void Add(TransactionAuditLog entry) => db.AuditLogs.Add(entry);

    /// <summary>UPDLOCK: a second posting to the same account waits here until the first one commits or rolls back.</summary>
    private Task<LedgerAccount?> LockAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.LedgerAccounts
            .FromSql($"SELECT * FROM [transactions].[LedgerAccounts] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {accountId}")
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>First posting to an account. HOLDLOCK makes "insert if missing" safe when two postings arrive together.</summary>
    private Task<int> OpenAsync(AccountParty party, DateTimeOffset nowUtc, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO [transactions].[LedgerAccounts] ([Id], [Kind], [Currency], [BranchCode], [Balance], [OpenedAtUtc], [LastPostedAtUtc])
            SELECT {party.AccountId}, 1, {party.Currency}, {party.BranchCode}, 0, {nowUtc}, {nowUtc}
            WHERE NOT EXISTS (SELECT 1 FROM [transactions].[LedgerAccounts] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {party.AccountId});
            """,
            cancellationToken);
}

internal sealed class TransactionUnitOfWork(TransactionManagementDbContext db) : ITransactionUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(
                async ct =>
                {
                    // A retry must not see what the failed attempt left behind.
                    db.ChangeTracker.Clear();
                    await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                    var result = await work(ct);
                    await transaction.CommitAsync(ct);
                    return result;
                },
                cancellationToken);
        }
        catch (Exception ex) when (SqlConflicts.IsConflict(ex))
        {
            throw new ConflictException("Another request changed the same data at the same moment. Please try again with the same idempotency key.", ex);
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal static class SqlConflicts
{
    private const int Deadlock = 1205;
    private const int DuplicateKeyIndex = 2601;
    private const int DuplicateKeyConstraint = 2627;

    /// <summary>A lost race: stale row version, duplicate idempotency key or second reversal, or deadlock victim.</summary>
    public static bool IsConflict(Exception? exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is DbUpdateConcurrencyException or SqlException { Number: Deadlock or DuplicateKeyIndex or DuplicateKeyConstraint })
            {
                return true;
            }
        }

        return false;
    }
}
