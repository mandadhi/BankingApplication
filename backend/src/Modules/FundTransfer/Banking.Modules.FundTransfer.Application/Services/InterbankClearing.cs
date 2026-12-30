using Banking.BuildingBlocks.Application.Settings;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace Banking.Modules.FundTransfer.Application.Services;

/// <summary>
/// Development stand-in for the interbank clearing network: after the administrator's clearing time, settles transfers, except
/// those to account numbers ending in 0000, which the "receiving bank" returns (funds are credited back).
/// </summary>
internal sealed partial class SyntheticInterbankClearing(
    ITransferRepository transfers,
    IMoneyLedger ledger,
    IFundTransferUnitOfWork unitOfWork,
    IBankSettings settings,
    TimeProvider time,
    ILogger<SyntheticInterbankClearing> logger) : IInterbankClearingProcessor
{
    public const string Actor = "system:clearing-network";

    public async Task<int> SettleDueAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var delay = TimeSpan.FromSeconds(await settings.GetIntegerAsync(FundTransferSettings.ClearingDelaySeconds, cancellationToken));
        var due = await transfers.ListDueForClearingAsync(now - delay, 50, cancellationToken);
        var settled = 0;
        foreach (var transferId in due)
        {
            // One database transaction each: a transfer that cannot settle is retried next time and does not hold back the others.
            try
            {
                settled += await unitOfWork.ExecuteAsync(ct => SettleAsync(transferId, now, ct), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogNotSettled(logger, transferId, ex);
            }
        }

        return settled;
    }

    private async Task<int> SettleAsync(Guid transferId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var transfer = await transfers.GetByIdAsync(transferId, cancellationToken);
        if (transfer is not { Status: TransferStatus.Processing })
        {
            return 0;
        }

        if (transfer.BeneficiaryAccountNumber!.EndsWith("0000", StringComparison.Ordinal))
        {
            await ledger.PostAsync(
                new LedgerPostingRequest(LedgerPostingKind.InterbankReturn, null, transfer.SourceAccountId, transfer.Amount, transfer.Currency, Actor)
                {
                    CreditText = $"Returned by {transfer.BankName} · {transfer.Reference}",
                    ExternalId = transfer.Id,
                },
                cancellationToken);
            transfer.Return("The receiving bank returned the payment: beneficiary account is closed.", now);
        }
        else
        {
            transfer.Complete(now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return 1;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Interbank transfer {TransferId} could not be settled")]
    private static partial void LogNotSettled(ILogger logger, Guid transferId, Exception exception);
}

/// <summary>No clearing network is connected: interbank transfers stay in Processing.</summary>
internal sealed class UnavailableInterbankClearing : IInterbankClearingProcessor
{
    public Task<int> SettleDueAsync(CancellationToken cancellationToken) => Task.FromResult(0);
}
