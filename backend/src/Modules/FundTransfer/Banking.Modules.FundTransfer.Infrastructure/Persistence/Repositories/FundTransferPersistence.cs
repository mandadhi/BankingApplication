using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Contracts.Services;
using Banking.Modules.FundTransfer.Domain.Banks;
using Banking.Modules.FundTransfer.Domain.Fx;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence.Repositories;

internal sealed class TransferRepository(FundTransferDbContext db) : ITransferRepository
{
    public Task<Transfer?> GetByIdAsync(Guid transferId, CancellationToken cancellationToken) =>
        db.Transfers.SingleOrDefaultAsync(t => t.Id == transferId, cancellationToken);

    public void Add(Transfer transfer) => db.Transfers.Add(transfer);

    public async Task<decimal> SumPendingReviewSinceAsync(Guid sourceAccountId, DateTimeOffset sinceUtc, CancellationToken cancellationToken) =>
        await db.Transfers
            .Where(t => t.SourceAccountId == sourceAccountId && t.InitiatedAtUtc >= sinceUtc && t.Status == TransferStatus.PendingReview)
            .SumAsync(t => (decimal?)t.Amount, cancellationToken) ?? 0m;

    public async Task<IReadOnlyList<Guid>> ListDueForClearingAsync(DateTimeOffset processingBeforeUtc, int max, CancellationToken cancellationToken) =>
        await db.Transfers
            .Where(t => t.Type == TransferType.Interbank && t.Status == TransferStatus.Processing && t.ProcessingStartedAtUtc <= processingBeforeUtc)
            .OrderBy(t => t.ProcessingStartedAtUtc)
            .Take(max)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);
}

internal sealed class FundTransferUnitOfWork(FundTransferDbContext db) : IFundTransferUnitOfWork
{
    private const int Deadlock = 1205;

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(
                async ct =>
                {
                    // A retry must not see what the failed attempt left behind.
                    db.ChangeTracker.Clear();
                    await using var transaction = await db.Database.BeginTransactionAsync(ct);
                    var result = await work(ct);
                    await CommitAsync(transaction, ct);
                    return result;
                },
                cancellationToken);
        }
        catch (Exception ex) when (IsLostRace(ex))
        {
            throw BalanceChanged(ex);
        }
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw BalanceChanged(ex);
        }
    }

    /// <summary>
    /// A commit whose answer was lost may have succeeded. Repeating the work could then pay twice, so the failure is
    /// wrapped to stop the automatic retry; the user checks the history first.
    /// </summary>
    private static async Task CommitAsync(IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !IsLostRace(ex))
        {
            throw new InvalidOperationException("The database did not confirm the commit. Check the account's entries before trying again.", ex);
        }
    }

    private static ConflictException BalanceChanged(Exception ex) =>
        new("The account balance changed while this was being processed. Please try again.", ex);

    private static bool IsLostRace(Exception? exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is DbUpdateConcurrencyException or SqlException { Number: Deadlock })
            {
                return true;
            }
        }

        return false;
    }
}

internal sealed class TransferQueries(FundTransferDbContext db) : ITransferQueries
{
    public async Task<(TransferDto Transfer, TransferVisibility Visibility)?> GetAsync(Guid transferId, CancellationToken cancellationToken)
    {
        var t = await db.Transfers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == transferId, cancellationToken);
        return t is null ? null : (ToDto(t), new TransferVisibility(t.SourceCustomerId, t.DestinationCustomerId, t.BranchCode, t.DestinationBranchCode));
    }

    public async Task<PagedResult<TransferDto>> ListAsync(TransferListCriteria c, CancellationToken cancellationToken)
    {
        var query = db.Transfers.AsNoTracking();
        if (!c.ScopeIsGlobal)
        {
            var branches = c.ScopeBranchCodes.ToList();
            var customer = c.ScopeCustomerId;
            query = query.Where(t =>
                (customer != null && (t.SourceCustomerId == customer || t.DestinationCustomerId == customer))
                || branches.Contains(t.BranchCode)
                || (t.DestinationBranchCode != null && branches.Contains(t.DestinationBranchCode)));
        }

        if (c.Status is not null)
        {
            var status = Enum.Parse<TransferStatus>(c.Status);
            query = query.Where(t => t.Status == status);
        }

        if (c.Type is not null)
        {
            var type = Enum.Parse<TransferType>(c.Type);
            query = query.Where(t => t.Type == type);
        }

        if (c.AccountId is { } accountId)
        {
            query = query.Where(t => t.SourceAccountId == accountId || t.DestinationAccountId == accountId);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(t => t.InitiatedAtUtc).ThenBy(t => t.Id)
            .Skip((c.Page - 1) * c.PageSize).Take(c.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<TransferDto>(rows.Select(ToDto).ToList(), c.Page, c.PageSize, total);
    }

    public Task<bool> HasUnsettledAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.Transfers.AnyAsync(
            t => (t.SourceAccountId == accountId || t.DestinationAccountId == accountId)
                && (t.Status == TransferStatus.PendingReview || t.Status == TransferStatus.Processing),
            cancellationToken);

    public async Task<TransferStatistics> GetStatisticsAsync(DateTimeOffset monthStartUtc, DateTimeOffset dayStartUtc, CancellationToken cancellationToken)
    {
        var transfers = db.Transfers.AsNoTracking();
        var today = await transfers.CountAsync(t => t.InitiatedAtUtc >= dayStartUtc, cancellationToken);
        var month = transfers.Where(t => t.InitiatedAtUtc >= monthStartUtc);
        var thisMonth = await month.CountAsync(cancellationToken);
        var pending = await transfers.CountAsync(t => t.Status == TransferStatus.PendingReview, cancellationToken);
        var failed = await month.CountAsync(t => t.Status == TransferStatus.Failed || t.Status == TransferStatus.Returned, cancellationToken);
        var byType = await month.GroupBy(t => t.Type).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var volume = await month.Where(t => t.Status == TransferStatus.Completed)
            .GroupBy(t => t.Currency).Select(g => new { Currency = g.Key, Amount = g.Sum(t => t.Amount) })
            .ToListAsync(cancellationToken);

        return new TransferStatistics(
            today,
            thisMonth,
            pending,
            failed,
            Enum.GetValues<TransferType>().ToDictionary(t => t.ToString(), t => byType.FirstOrDefault(x => x.Key == t)?.Count ?? 0),
            volume.OrderBy(v => v.Currency, StringComparer.Ordinal).Select(v => new CurrencyAmount(v.Currency, v.Amount)).ToList(),
            new Dictionary<string, int>());
    }

    private static TransferDto ToDto(Transfer t) => new(
        t.Id, t.Reference, t.Type.ToString(), t.Status.ToString(), t.SourceAccountId, t.SourceAccountMasked, t.DestinationAccountId,
        t.DestinationAccountMasked, t.BeneficiaryName, t.BankCode, t.BankName, t.Amount, t.Currency, t.Remarks, t.BranchCode,
        t.InitiatedBy, t.InitiatedAtUtc, t.ReviewedBy, t.ReviewedAtUtc, t.CompletedAtUtc, t.FailureReason,
        t.DestinationAmount, t.DestinationCurrency, t.ExchangeRate);
}

internal sealed class ExchangeRateRepository(FundTransferDbContext db) : IExchangeRateRepository
{
    public async Task<IReadOnlyList<ExchangeRate>> ListAsync(CancellationToken cancellationToken) =>
        await db.ExchangeRates.OrderBy(r => r.Currency).ToListAsync(cancellationToken);

    public Task<ExchangeRate?> GetAsync(string currency, CancellationToken cancellationToken) =>
        db.ExchangeRates.SingleOrDefaultAsync(r => r.Currency == currency, cancellationToken);

    public void Add(ExchangeRate rate) => db.ExchangeRates.Add(rate);
}

internal sealed class PartnerBankRepository(FundTransferDbContext db) : IPartnerBankRepository
{
    public async Task<IReadOnlyList<PartnerBank>> ListAsync(bool enabledOnly, CancellationToken cancellationToken) =>
        await db.PartnerBanks.Where(b => !enabledOnly || b.IsEnabled).OrderBy(b => b.Name).ToListAsync(cancellationToken);

    public Task<PartnerBank?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.PartnerBanks.SingleOrDefaultAsync(b => b.Code == code, cancellationToken);

    public void Add(PartnerBank bank) => db.PartnerBanks.Add(bank);
}
