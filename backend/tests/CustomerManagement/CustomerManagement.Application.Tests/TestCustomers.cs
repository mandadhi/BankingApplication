using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using NSubstitute;

namespace CustomerManagement.Application.Tests;

internal static class TestCustomers
{
    public static Customer Create() => Customer.Register(
        Guid.NewGuid(),
        new PersonalDetails("Asha", "Rao", "asha@example.com", "+1 555 0100", new DateOnly(1990, 5, 1), "1 Main St", "Springfield", "12345", "USA", "Engineer"),
        new NationalIdentity("hash", "1234"),
        DateTimeOffset.UtcNow);

    public static AccountStatusSnapshot Account(Guid customerId, string branch) => new(Guid.NewGuid(), customerId, "Active", "USD", branch, true);

    public static AccountActivatedIntegrationEvent AccountActivated(Guid customerId, string actedBy) =>
        new(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), customerId, actedBy, "BR001");
}

/// <summary>The real audit writer, keeping its rows in memory.</summary>
internal sealed class AuditSink : ICustomerAuditLogStore
{
    public AuditSink() => Writer = new CustomerAuditWriter(this, Substitute.For<ICurrentUser>(), Substitute.For<ICorrelationContext>(), TimeProvider.System);

    public CustomerAuditWriter Writer { get; }

    public List<CustomerAuditLog> Entries { get; } = [];

    public void Add(CustomerAuditLog entry) => Entries.Add(entry);
}
