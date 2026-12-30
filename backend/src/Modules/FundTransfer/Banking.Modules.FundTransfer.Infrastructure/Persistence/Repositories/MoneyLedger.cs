using Banking.BuildingBlocks.Domain;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Domain;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Microsoft.EntityFrameworkCore.Storage;

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence.Repositories;

/// <summary>Posts to the Transaction Management ledger inside this module's open database transaction.</summary>
internal sealed class MoneyLedger(FundTransferDbContext db, ILedgerPostingApi postings) : IMoneyLedger
{
    public async Task<LedgerPostingReceipt> PostAsync(LedgerPostingRequest request, CancellationToken cancellationToken)
    {
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction()
            ?? throw new InvalidOperationException("Money can only be posted inside IFundTransferUnitOfWork.ExecuteAsync.");
        try
        {
            return await postings.PostAsync(request, transaction, cancellationToken);
        }
        catch (DomainException ex) when (TransferCode(ex.Code) is { } code)
        {
            // Keep the error codes this module's API has always returned.
            throw new DomainException(code, ex.Message);
        }
    }

    private static string? TransferCode(string code) => code switch
    {
        LedgerPostingErrors.InsufficientFunds => TransferErrors.InsufficientFunds,
        LedgerPostingErrors.AccountNotActive => TransferErrors.AccountNotActive,
        LedgerPostingErrors.PerTransactionLimitExceeded or LedgerPostingErrors.DailyLimitExceeded => TransferErrors.DailyLimitExceeded,
        _ => null,
    };
}
