using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Domain.Common;
using Microsoft.Extensions.Options;

namespace Banking.Modules.AccountManagement.Infrastructure.Integrations;

/// <summary>
/// Default until the Customer Management module exists: refuses to answer, so account opening fails closed with
/// HTTP 503 instead of opening accounts for unverified customers.
/// </summary>
internal sealed class UnavailableCustomerEligibilityService : ICustomerEligibilityService
{
    public Task<CustomerEligibility> CheckAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        throw new DependencyUnavailableException("CustomerManagement", "Customer verification is not available.");
}

/// <summary>
/// Development only. Treats the configured synthetic customer ids as existing and eligible; every other id is
/// "not found". Registration outside Development is refused at start-up.
/// </summary>
internal sealed class SyntheticCustomerEligibilityService(IOptions<AccountIntegrationOptions> options) : ICustomerEligibilityService
{
    public Task<CustomerEligibility> CheckAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        Task.FromResult(options.Value.SyntheticCustomerIds.Contains(customerId.Value)
            ? CustomerEligibility.Eligible
            : new CustomerEligibility(CustomerEligibilityStatus.NotFound, "Customer was not found."));
}
