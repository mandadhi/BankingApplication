using System.Data.Common;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Modules.TransactionManagement.Infrastructure.Integration;

/// <summary>
/// Joins the caller's database transaction: a context of our own, in its own scope, on the caller's connection.
/// All modules share one database, so this is a single local transaction and both modules commit together.
/// </summary>
internal sealed class LedgerPostingApi(IServiceScopeFactory scopeFactory) : ILedgerPostingApi
{
    public async Task<LedgerPostingReceipt> PostAsync(LedgerPostingRequest request, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TransactionManagementDbContext>();
        db.Database.SetDbConnection(transaction.Connection ?? throw new InvalidOperationException("The caller's transaction is already finished."), contextOwnsConnection: false);
        await db.Database.UseTransactionAsync(transaction, cancellationToken);
        return await scope.ServiceProvider.GetRequiredService<ILedgerPostingService>().PostAsync(request, cancellationToken);
    }
}
