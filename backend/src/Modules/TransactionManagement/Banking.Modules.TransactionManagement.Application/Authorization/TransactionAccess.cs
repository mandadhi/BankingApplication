using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;

namespace Banking.Modules.TransactionManagement.Application.Authorization;

/// <summary>Resource-level rules. Out of scope is reported as "not found" so callers learn nothing about other data.</summary>
internal static class TransactionAccess
{
    /// <summary>Staff of the branch, or a bank-wide role. Never the owner.</summary>
    public static bool CanServe(UserAccessScope scope, AccountStatusSnapshot account) => scope.CanAccessBranch(account.BranchCode);

    public static bool Owns(UserAccessScope scope, AccountStatusSnapshot account) =>
        scope.CustomerId is { } customer && customer == account.CustomerId;

    public static bool CanSee(UserAccessScope scope, FinancialTransaction t) =>
        scope.IsGlobal
        || (scope.CustomerId is { } own && (own == t.SourceCustomerId || own == t.DestinationCustomerId))
        || CanServe(scope, t);

    /// <summary>The caller works at a branch involved in the transaction.</summary>
    public static bool CanServe(UserAccessScope scope, FinancialTransaction t) =>
        scope.IsGlobal
        || (t.SourceBranchCode is { } source && scope.BranchCodes.Contains(source))
        || (t.DestinationBranchCode is { } destination && scope.BranchCodes.Contains(destination));

    public static async Task<AccountStatusSnapshot> RequireAsync(
        IAccountModuleApi accounts, Guid accountId, Func<AccountStatusSnapshot, bool> allowed, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAccountStatusAsync(accountId, cancellationToken);
        return account is not null && allowed(account) ? account : throw new NotFoundException("Account", accountId);
    }

    /// <summary>Lists and totals are for one customer or account, unless the caller may browse.</summary>
    public static void RequireSubject(ICurrentUser user, Guid? customerId, Guid? accountId)
    {
        if (customerId is null && accountId is null && !user.HasPermission(TransactionPermissions.Browse))
        {
            throw new ValidationException([new(nameof(customerId), "Open a customer or an account to see its transactions.")]);
        }
    }

    public static AccountParty ToParty(this AccountStatusSnapshot account) =>
        new(account.AccountId, account.CustomerId, account.BranchCode, account.MaskedAccountNumber, account.Currency);
}
