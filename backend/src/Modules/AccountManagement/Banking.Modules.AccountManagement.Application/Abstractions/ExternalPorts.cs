using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;

namespace Banking.Modules.AccountManagement.Application.Abstractions;

/// <summary>
/// Port to the customer domain. Account Management owns this interface (consumer-driven contract); an adapter will
/// call the Customer Management module's public contract once it exists. Implementations throw
/// <see cref="Banking.BuildingBlocks.Application.Exceptions.DependencyUnavailableException"/> when they cannot answer:
/// the check fails closed.
/// </summary>
public interface ICustomerEligibilityService
{
    Task<CustomerEligibility> CheckAsync(CustomerId customerId, CancellationToken cancellationToken);
}

public enum CustomerEligibilityStatus
{
    Eligible = 1,
    NotFound = 2,
    Ineligible = 3,
}

public sealed record CustomerEligibility(CustomerEligibilityStatus Status, string? Reason = null)
{
    public static readonly CustomerEligibility Eligible = new(CustomerEligibilityStatus.Eligible);
}

/// <summary>
/// Port to the future Ledger / Transaction module, the only owner of balances. Account Management reads balances
/// through this port and never writes them.
/// </summary>
public interface IAccountBalanceProvider
{
    Task<AccountBalanceReference> GetBalanceAsync(AccountId accountId, Currency currency, CancellationToken cancellationToken);
}

/// <summary>Port to Fund Transfer: money still on its way out of, back to or into an account.</summary>
public interface IUnsettledTransferCheck
{
    Task<bool> HasUnsettledAsync(AccountId accountId, CancellationToken cancellationToken);
}
