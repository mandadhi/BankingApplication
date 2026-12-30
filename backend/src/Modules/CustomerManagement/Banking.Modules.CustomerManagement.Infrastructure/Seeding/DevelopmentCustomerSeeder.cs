using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.CustomerManagement.Infrastructure.Seeding;

/// <summary>
/// Development only: profiles for the synthetic customers that already have seeded accounts. Customers without a
/// profile (such as dev-newcustomer) go through onboarding in the UI. Runs once.
/// </summary>
internal sealed class DevelopmentCustomerSeeder(CustomerManagementDbContext db, INationalIdProtector protector, TimeProvider time) : IDevelopmentDataSeeder
{
    private static readonly (Guid Id, string First, string Last, string Email, string City, string Occupation, string NationalId)[] Customers =
    [
        (Guid.Parse("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192"), "Priya", "Sharma", "priya.sharma@example.test", "Springfield", "Software engineer", "SYN-100001"),
        (Guid.Parse("1c9d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f"), "Daniel", "Okoro", "daniel.okoro@example.test", "Riverton", "Teacher", "SYN-100002"),
        (Guid.Parse("7a6b5c4d-3e2f-4a1b-9c8d-7e6f5a4b3c2d"), "Mei", "Tanaka", "mei.tanaka@example.test", "Lakeside", "Architect", "SYN-100003"),
    ];

    public int Order => 50;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.Customers.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = time.GetUtcNow();
        var index = 0;
        foreach (var c in Customers)
        {
            var details = new PersonalDetails(
                c.First, c.Last, c.Email, $"+1 555 010{index}", new DateOnly(1985 + index * 3, 3 + index, 12),
                $"{12 + index} Synthetic Street", c.City, $"1000{index}", "United States", c.Occupation);
            var customer = Customer.Register(c.Id, details, protector.Protect(c.NationalId), now.AddDays(-40 + index));
            customer.MarkVerified(now.AddDays(-35 + index));
            customer.Activate(now.AddDays(-35 + index));
            db.Customers.Add(customer);
            index++;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
