using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Contracts.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;

namespace Banking.Modules.FundTransfer.Application.ModuleApi;

internal sealed class FundTransferModuleApi(ITransferQueries queries, ITransactionModuleApi transactions) : IFundTransferModuleApi
{
    public async Task<TransferStatistics> GetStatisticsAsync(DateTimeOffset monthStartUtc, DateTimeOffset dayStartUtc, CancellationToken cancellationToken)
    {
        var transfers = await queries.GetStatisticsAsync(monthStartUtc, dayStartUtc, cancellationToken);
        return transfers with { TransactionsThisMonthByBranch = await transactions.CountTransactionsByBranchAsync(monthStartUtc, cancellationToken) };
    }

    public Task<bool> HasUnsettledTransfersAsync(Guid accountId, CancellationToken cancellationToken) =>
        queries.HasUnsettledAsync(accountId, cancellationToken);
}
