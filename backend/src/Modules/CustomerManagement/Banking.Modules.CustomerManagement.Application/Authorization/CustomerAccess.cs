using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Domain.Customers;

namespace Banking.Modules.CustomerManagement.Application.Authorization;

/// <summary>
/// Resource-level rules. The staff directory and profiles are bank-wide; documents, applications and every change need
/// the customer's branch. Out of scope is reported as "not found".
/// </summary>
internal sealed class CustomerAccess(ICurrentUser currentUser, ICustomerRepository customers, IAccountModuleApi accounts)
{
    public Task<UserAccessScope> GetScopeAsync(CancellationToken cancellationToken) => currentUser.GetAccessScopeAsync(cancellationToken);

    /// <summary>The customer themselves, or any employee who may look customers up.</summary>
    public async Task<Customer> RequireVisibleAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        return scope.CustomerId == customerId || MayBrowse(scope) ? await LoadAsync(customerId, cancellationToken) : throw NotFound(customerId);
    }

    /// <summary>The customer themselves, an employee of their branch, or a bank-wide role.</summary>
    public async Task<Customer> RequireServedAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var scope = await GetScopeAsync(cancellationToken);
        if (scope.CustomerId != customerId && !MayBrowse(scope))
        {
            throw NotFound(customerId);
        }

        var customer = await LoadAsync(customerId, cancellationToken);
        return scope.CustomerId == customerId || await ServesAsync(scope, customer, cancellationToken) ? customer : throw NotFound(customerId);
    }

    /// <summary>As <see cref="RequireServedAsync"/>, but never the customer themselves: employees do not decide on their own record.</summary>
    public async Task<Customer> RequireServedByStaffAsync(Guid customerId, CancellationToken cancellationToken)
    {
        if ((await GetScopeAsync(cancellationToken)).CustomerId == customerId)
        {
            throw new ForbiddenAccessException("You cannot make decisions about your own customer record.");
        }

        return await RequireServedAsync(customerId, cancellationToken);
    }

    public bool MayBrowse(UserAccessScope scope) =>
        currentUser.HasPermission(CustomerPermissions.Read) && (scope.IsGlobal || scope.BranchCodes.Count > 0);

    /// <summary>
    /// Home branch, or a branch where the customer has an account. Someone no branch knows yet (signed up online, not
    /// applied) can be helped anywhere.
    /// </summary>
    private async Task<bool> ServesAsync(UserAccessScope scope, Customer customer, CancellationToken cancellationToken)
    {
        if (scope.IsGlobal || (customer.HomeBranchCode is { } home && scope.BranchCodes.Contains(home)))
        {
            return true;
        }

        var own = await accounts.ListCustomerAccountsAsync(customer.Id, cancellationToken);
        return own.Count == 0 ? customer.HomeBranchCode is null : own.Any(a => scope.BranchCodes.Contains(a.BranchCode));
    }

    private async Task<Customer> LoadAsync(Guid customerId, CancellationToken cancellationToken) =>
        await customers.GetByIdAsync(customerId, cancellationToken) ?? throw NotFound(customerId);

    private static NotFoundException NotFound(Guid customerId) => new("Customer", customerId);
}
