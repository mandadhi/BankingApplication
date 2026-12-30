using Banking.BuildingBlocks.Application.Settings;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Contracts.Services;

namespace Banking.Modules.CustomerManagement.Application.ModuleApi;

internal sealed class CustomerModuleApi(ICustomerQueries queries, IBankSettings settings) : ICustomerModuleApi
{
    public async Task<CustomerSnapshot?> GetCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        await queries.GetSnapshotAsync(customerId, await settings.GetBooleanAsync(CustomerSettings.RequireOnboarding, cancellationToken), cancellationToken);

    public Task<CustomerStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken) =>
        queries.GetStatisticsAsync(sinceUtc, cancellationToken);
}
