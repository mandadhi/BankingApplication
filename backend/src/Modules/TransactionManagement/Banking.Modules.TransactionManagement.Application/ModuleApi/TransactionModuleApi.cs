using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.ModuleApi;

internal sealed class TransactionModuleApi(ITransactionQueries queries, ITransactionStore store, TimeProvider time) : ITransactionModuleApi
{
    public Task<AccountBalanceSnapshot?> GetBalanceAsync(Guid accountId, CancellationToken cancellationToken) =>
        queries.GetBalanceAsync(accountId, cancellationToken);

    public async Task<TransferAllowance> GetTransferAllowanceAsync(Guid accountId, string currency, CancellationToken cancellationToken)
    {
        var limit = await store.GetLimitAsync(TransactionType.Transfer, currency, cancellationToken);
        var used = await store.SumUsedAsync(accountId, TransactionType.Transfer, time.GetUtcNow().StartOfUtcDay(), cancellationToken);
        return new TransferAllowance(limit?.PerTransaction ?? 0m, limit?.Daily ?? 0m, used);
    }

    public Task<StatementPage> ListStatementAsync(Guid accountId, int page, int pageSize, CancellationToken cancellationToken) =>
        queries.ListStatementAsync(accountId, page, pageSize, cancellationToken);

    public Task<IReadOnlyDictionary<string, int>> CountTransactionsByBranchAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken) =>
        queries.CountByBranchAsync(sinceUtc, cancellationToken);
}
