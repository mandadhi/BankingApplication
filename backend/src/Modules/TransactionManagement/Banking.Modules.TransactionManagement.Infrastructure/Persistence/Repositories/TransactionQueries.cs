using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.TransactionManagement.Infrastructure.Persistence.Repositories;

internal sealed class TransactionQueries(TransactionManagementDbContext db, TimeProvider time) : ITransactionQueries
{
    public Task<TransactionRecord?> GetAsync(Guid transactionId, CancellationToken cancellationToken) =>
        LoadAsync(db.Transactions.Where(t => t.Id == transactionId), cancellationToken);

    public Task<TransactionRecord?> GetByReferenceAsync(string reference, CancellationToken cancellationToken) =>
        LoadAsync(db.Transactions.Where(t => t.Reference == reference), cancellationToken);

    public async Task<PagedResult<FinancialTransaction>> ListAsync(TransactionListCriteria c, CancellationToken cancellationToken)
    {
        var query = InScope(c.Scope, c.CustomerId, c.AccountId, c.From, c.To);
        if (c.Type is { } type)
        {
            query = query.Where(t => t.Type == type);
        }

        if (c.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (!string.IsNullOrEmpty(c.Reference))
        {
            query = query.Where(t => t.Reference.Contains(c.Reference));
        }

        var total = await query.CountAsync(cancellationToken);
        var sorted = (c.Sort, c.Descending) switch
        {
            (TransactionSort.Amount, true) => query.OrderByDescending(t => t.Amount),
            (TransactionSort.Amount, false) => query.OrderBy(t => t.Amount),
            (TransactionSort.Reference, true) => query.OrderByDescending(t => t.Reference),
            (TransactionSort.Reference, false) => query.OrderBy(t => t.Reference),
            (_, true) => query.OrderByDescending(t => t.InitiatedAtUtc),
            _ => query.OrderBy(t => t.InitiatedAtUtc),
        };
        var items = await sorted.ThenByDescending(t => t.Id).Skip((c.Page - 1) * c.PageSize).Take(c.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<FinancialTransaction>(items, c.Page, c.PageSize, total);
    }

    public async Task<TransactionSummaryDto> SummarizeAsync(TransactionScope scope, Guid? customerId, Guid? accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // Opening balances are bookkeeping, not customer activity.
        var groups = await InScope(scope, customerId, accountId, from, to)
            .Where(t => t.Type != TransactionType.OpeningBalance)
            .GroupBy(t => new { t.InitiatedAtUtc.Date, t.Type, t.Status, t.Currency })
            .Select(g => new { g.Key.Date, g.Key.Type, g.Key.Status, g.Key.Currency, Count = g.Count(), Amount = g.Sum(t => t.Amount) })
            .ToListAsync(cancellationToken);

        int CountOf(TransactionStatus status) => groups.Where(g => g.Status == status).Sum(g => g.Count);

        var completed = groups.Where(g => g.Status == TransactionStatus.Completed)
            .Select(g => (Date: DateOnly.FromDateTime(g.Date), g.Currency, Limit: TransactionLimit.TypeFor(g.Type), g.Count, g.Amount))
            .Where(g => g.Limit is not null)
            .ToList();

        AmountCountDto Total(string currency, TransactionType type)
        {
            var matching = completed.Where(g => g.Currency == currency && g.Limit == type).ToList();
            return new AmountCountDto(matching.Sum(g => g.Count), matching.Sum(g => g.Amount));
        }

        return new TransactionSummaryDto(
            from,
            to,
            groups.Sum(g => g.Count),
            CountOf(TransactionStatus.Completed),
            CountOf(TransactionStatus.Failed),
            CountOf(TransactionStatus.Reversed),
            groups.GroupBy(g => g.Status).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.Sum(x => x.Count)),
            [.. completed.Select(g => g.Currency).Distinct().Order(StringComparer.Ordinal).Select(currency => new CurrencySummaryDto(
                currency, Total(currency, TransactionType.Deposit), Total(currency, TransactionType.Withdrawal), Total(currency, TransactionType.Transfer)))],
            [.. completed.GroupBy(g => (g.Date, g.Currency)).OrderBy(g => g.Key.Date).ThenBy(g => g.Key.Currency, StringComparer.Ordinal).Select(g => new DailySummaryDto(
                g.Key.Date,
                g.Key.Currency,
                g.Where(x => x.Limit == TransactionType.Deposit).Sum(x => x.Amount),
                g.Where(x => x.Limit == TransactionType.Withdrawal).Sum(x => x.Amount),
                g.Where(x => x.Limit == TransactionType.Transfer).Sum(x => x.Amount),
                g.Sum(x => x.Count)))]);
    }

    public async Task<IReadOnlyList<DailyFlow>> ListDailyFlowAsync(
        TransactionScope scope, Guid? customerId, Guid? accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // Each entry counts for the side it was posted to: a payment between two customers is a debit for one of them
        // and a credit for the other, and only the side in scope may be counted.
        var transactions = InScope(scope, customerId, accountId, from, to);
        var sides =
            from e in db.LedgerEntries.AsNoTracking()
            join t in transactions on e.TransactionId equals t.Id
            where e.BalanceAfter != null && t.Type != TransactionType.OpeningBalance
            select new
            {
                e.LedgerAccountId,
                e.PostedAtUtc,
                e.Currency,
                e.Direction,
                e.Amount,
                CustomerId = e.LedgerAccountId == t.SourceAccountId ? t.SourceCustomerId : t.DestinationCustomerId,
                BranchCode = e.LedgerAccountId == t.SourceAccountId ? t.SourceBranchCode : t.DestinationBranchCode,
            };
        if (!scope.IsGlobal)
        {
            var own = scope.CustomerId;
            var branches = scope.BranchCodes.ToList();
            sides = sides.Where(s => (own != null && s.CustomerId == own) || (s.BranchCode != null && branches.Contains(s.BranchCode)));
        }

        if (customerId is { } customer)
        {
            sides = sides.Where(s => s.CustomerId == customer);
        }

        if (accountId is { } account)
        {
            sides = sides.Where(s => s.LedgerAccountId == account);
        }

        var rows = await sides
            .GroupBy(s => new { s.PostedAtUtc.Date, s.Currency, s.Direction })
            .Select(g => new { g.Key.Date, g.Key.Currency, g.Key.Direction, Count = g.Count(), Amount = g.Sum(s => s.Amount) })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new DailyFlow(DateOnly.FromDateTime(r.Date), r.Currency, r.Direction, r.Count, r.Amount))];
    }

    public async Task<IReadOnlyList<TransactionLimit>> ListLimitsAsync(CancellationToken cancellationToken) =>
        await db.Limits.AsNoTracking().OrderBy(l => l.Type).ThenBy(l => l.Currency).ToListAsync(cancellationToken);

    public async Task<AccountBalanceSnapshot?> GetBalanceAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await db.LedgerAccounts.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == accountId && a.Kind == LedgerAccountKind.Customer, cancellationToken);
        return account is null ? null : new AccountBalanceSnapshot(account.Id, account.Currency, account.AvailableBalance, time.GetUtcNow());
    }

    public async Task<StatementPage> ListStatementAsync(Guid accountId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var entries = db.LedgerEntries.AsNoTracking().Where(e => e.LedgerAccountId == accountId && e.BalanceAfter != null);
        var total = await entries.CountAsync(cancellationToken);
        var rows = await entries
            .OrderByDescending(e => e.PostedAtUtc).ThenByDescending(e => e.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Join(db.Transactions, e => e.TransactionId, t => t.Id, (e, t) => new { Entry = e, t.Type, t.ExternalId })
            .ToListAsync(cancellationToken);
        return new StatementPage(
            [.. rows.OrderByDescending(r => r.Entry.PostedAtUtc).ThenByDescending(r => new System.Data.SqlTypes.SqlGuid(r.Entry.Id)).Select(r => new StatementEntry(
                r.Entry.Id, accountId, StatementKinds.For(r.Type, r.Entry.Direction), r.Entry.SignedAmount, r.Entry.Currency,
                r.Entry.BalanceAfter!.Value, r.Entry.Description, r.ExternalId, r.Entry.PostedAtUtc))],
            total);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByBranchAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken)
    {
        TransactionType[] counted = [TransactionType.Deposit, TransactionType.Withdrawal, TransactionType.Transfer, TransactionType.InterbankTransfer];
        return await db.Transactions.AsNoTracking()
            .Where(t => t.InitiatedAtUtc >= sinceUtc && counted.Contains(t.Type) && (t.Status == TransactionStatus.Completed || t.Status == TransactionStatus.Reversed))
            .GroupBy(t => t.SourceBranchCode ?? t.DestinationBranchCode!)
            .Select(g => new { Branch = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Branch, x => x.Count, cancellationToken);
    }

    private IQueryable<FinancialTransaction> InScope(TransactionScope scope, Guid? customerId, Guid? accountId, DateOnly? from, DateOnly? to)
    {
        var query = db.Transactions.AsNoTracking();
        if (!scope.IsGlobal)
        {
            var customer = scope.CustomerId;
            var branches = scope.BranchCodes.ToList();
            query = query.Where(t =>
                (customer != null && (t.SourceCustomerId == customer || t.DestinationCustomerId == customer))
                || (t.SourceBranchCode != null && branches.Contains(t.SourceBranchCode))
                || (t.DestinationBranchCode != null && branches.Contains(t.DestinationBranchCode)));
        }

        if (customerId is { } subject)
        {
            query = query.Where(t => t.SourceCustomerId == subject || t.DestinationCustomerId == subject);
        }

        if (accountId is { } account)
        {
            query = query.Where(t => t.SourceAccountId == account || t.DestinationAccountId == account);
        }

        if (from is { } first)
        {
            var start = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(t => t.InitiatedAtUtc >= start);
        }

        if (to is { } last)
        {
            var end = new DateTimeOffset(last.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(t => t.InitiatedAtUtc < end);
        }

        return query;
    }

    private async Task<TransactionRecord?> LoadAsync(IQueryable<FinancialTransaction> source, CancellationToken cancellationToken)
    {
        var transaction = await source.AsNoTracking().Include(t => t.Entries).SingleOrDefaultAsync(cancellationToken);
        if (transaction is null)
        {
            return null;
        }

        var reversal = await db.Reversals.AsNoTracking()
            .FirstOrDefaultAsync(r => r.OriginalTransactionId == transaction.Id || r.ReversalTransactionId == transaction.Id, cancellationToken);
        var audit = await db.AuditLogs.AsNoTracking().Where(a => a.TransactionId == transaction.Id).OrderBy(a => a.OccurredAtUtc).ToListAsync(cancellationToken);
        return new TransactionRecord(transaction, reversal, audit);
    }
}
