using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Contracts.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;

namespace Banking.Modules.AccountManagement.Infrastructure.Integrations;

/// <summary>Customer eligibility from the Customer Management module: the customer must have a complete profile.</summary>
internal sealed class CustomerModuleEligibilityService(ICustomerModuleApi customers) : ICustomerEligibilityService
{
    public async Task<CustomerEligibility> CheckAsync(CustomerId customerId, CancellationToken cancellationToken)
    {
        var snapshot = await customers.GetCustomerAsync(customerId.Value, cancellationToken);
        return snapshot switch
        {
            null => new CustomerEligibility(CustomerEligibilityStatus.NotFound, "Complete your personal details before applying for an account."),
            { IsEligibleForProducts: false } => new CustomerEligibility(CustomerEligibilityStatus.Ineligible, "The customer is not eligible for new accounts."),
            _ => CustomerEligibility.Eligible,
        };
    }
}

/// <summary>Transfers under review or in clearing, from the Fund Transfer module.</summary>
internal sealed class FundTransferUnsettledCheck(IFundTransferModuleApi transfers) : IUnsettledTransferCheck
{
    public Task<bool> HasUnsettledAsync(AccountId accountId, CancellationToken cancellationToken) =>
        transfers.HasUnsettledTransfersAsync(accountId.Value, cancellationToken);
}

/// <summary>Balances from the Transaction Management ledger, the only owner of balances.</summary>
internal sealed class LedgerAccountBalanceProvider(ITransactionModuleApi ledger, TimeProvider time) : IAccountBalanceProvider
{
    public async Task<AccountBalanceReference> GetBalanceAsync(AccountId accountId, Currency currency, CancellationToken cancellationToken)
    {
        var balance = await ledger.GetBalanceAsync(accountId.Value, cancellationToken);
        var amount = balance?.Balance ?? 0m;

        // No holds exist yet (transfers under review do not reserve funds), so available equals ledger.
        return new AccountBalanceReference(
            accountId,
            new Money(amount, currency),
            new Money(amount, currency),
            balance?.AsOfUtc ?? time.GetUtcNow(),
            "ledger");
    }
}
