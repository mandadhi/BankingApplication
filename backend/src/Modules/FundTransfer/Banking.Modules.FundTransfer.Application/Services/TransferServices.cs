using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Banking.Modules.TransactionManagement.Contracts.Services;

namespace Banking.Modules.FundTransfer.Application.Services;

/// <summary>Moves the money for a transfer in Processing. Internal transfers complete at once; interbank ones wait for clearing.</summary>
internal sealed class TransferExecutor(IMoneyLedger ledger, TimeProvider time)
{
    /// <remarks>limitsAlreadyChecked: True when an employee approved a transfer whose limits were checked at submission.</remarks>
    public async Task ExecuteAsync(Transfer transfer, string actor, bool limitsAlreadyChecked, CancellationToken cancellationToken)
    {
        var isInternal = transfer.Type == TransferType.Internal;
        var fx = (transfer.IsCrossCurrency, isInternal) switch
        {
            (false, _) => string.Empty,
            (true, true) => $" · {transfer.Amount:N2} {transfer.Currency} → {transfer.DestinationAmount:N2} {transfer.DestinationCurrency}",
            (true, false) => $" · they receive {transfer.DestinationAmount:N2} {transfer.DestinationCurrency}",
        };
        var recipient = isInternal ? transfer.DestinationAccountMasked : $"{transfer.BankName} {transfer.DestinationAccountMasked}";

        await ledger.PostAsync(
            new LedgerPostingRequest(
                isInternal ? LedgerPostingKind.InternalTransfer : LedgerPostingKind.InterbankTransfer,
                transfer.SourceAccountId, transfer.DestinationAccountId, transfer.Amount, transfer.Currency, actor)
            {
                DestinationAmount = isInternal ? transfer.DestinationAmount : transfer.Amount,
                DestinationCurrency = isInternal ? transfer.DestinationCurrency : transfer.Currency,
                Description = transfer.Remarks,
                DebitText = $"To {recipient} · {transfer.Reference}{fx}",
                CreditText = $"From {transfer.SourceAccountMasked} · {transfer.Reference}{fx}",
                ExternalId = transfer.Id,
                LimitsAlreadyChecked = limitsAlreadyChecked,
            },
            cancellationToken);

        if (isInternal)
        {
            transfer.Complete(time.GetUtcNow());
        }
    }
}

/// <summary>Resource-level visibility rules shared by the module's handlers.</summary>
internal static class TransferAccess
{
    /// <summary>Owner, staff of the account's branch, or a bank-wide role.</summary>
    public static bool CanSeeAccount(UserAccessScope scope, Guid customerId, string branchCode) =>
        scope.IsGlobal || scope.CustomerId == customerId || scope.BranchCodes.Contains(branchCode);

    /// <summary>Staff of the branch, or a bank-wide role. Never the owner.</summary>
    public static bool CanServeBranch(UserAccessScope scope, string branchCode) =>
        scope.IsGlobal || scope.BranchCodes.Contains(branchCode);

    public static bool CanSeeTransfer(UserAccessScope scope, TransferVisibility v) =>
        scope.IsGlobal
        || (scope.CustomerId is { } own && (own == v.SourceCustomerId || own == v.DestinationCustomerId))
        || scope.BranchCodes.Contains(v.BranchCode)
        || (v.DestinationBranchCode is not null && scope.BranchCodes.Contains(v.DestinationBranchCode));
}
