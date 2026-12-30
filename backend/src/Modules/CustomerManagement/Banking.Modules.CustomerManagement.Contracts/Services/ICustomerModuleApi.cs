namespace Banking.Modules.CustomerManagement.Contracts.Services;

/// <summary>
/// Synchronous contract other modules use for customer facts. Returns minimal snapshots only: never the
/// customer's address, identity document or contact details. No end-user scope is applied; callers authorize
/// their own operations.
/// </summary>
public interface ICustomerModuleApi
{
    Task<CustomerSnapshot?> GetCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    Task<CustomerStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
}

/// <param name="CustomerId">Customer identifier.</param>
/// <param name="FullName">Full name, for staff-facing screens.</param>
/// <param name="DisplayName">First name and last initial (e.g. "Priya S."), safe to show to other customers.</param>
/// <param name="KycStatus">Pending, Verified, Rejected or Expired.</param>
/// <param name="IsEligibleForProducts">True when the customer may open products under the bank's current onboarding policy.</param>
public sealed record CustomerSnapshot(Guid CustomerId, string FullName, string DisplayName, string KycStatus, bool IsEligibleForProducts)
{
    /// <summary>Prospect, Active, Suspended or Closed.</summary>
    public string Status { get; init; } = string.Empty;
}

public sealed record CustomerStatistics(int Total, int NewSince, int Verified);
