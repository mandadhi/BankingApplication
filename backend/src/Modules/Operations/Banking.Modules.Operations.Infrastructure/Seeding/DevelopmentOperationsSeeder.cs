using System.Globalization;
using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.Operations.Domain.Tasks;
using Banking.Modules.Operations.Domain.Workforce;
using Banking.Modules.Operations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.Operations.Infrastructure.Seeding;

/// <summary>
/// Development only: a staff directory matching the development identities (plus two colleagues who
/// cannot sign in, so the team board looks like a real branch), this month's targets, and tasks for the account
/// applications already waiting. Runs once.
/// </summary>
internal sealed class DevelopmentOperationsSeeder(OperationsDbContext db, IAccountModuleApi accounts, ICustomerModuleApi customers, TimeProvider time) : IDevelopmentDataSeeder
{
    public int Order => 300;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.Employees.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = time.GetUtcNow();
        db.Employees.AddRange(
            new Employee("dev-admin", "Avery Morgan", "avery.morgan@bank.example", "BankAdmin", "Head of Operations", null, null),
            new Employee("dev-auditor", "Robin Hale", "robin.hale@bank.example", "Auditor", "Internal Auditor", null, "dev-admin"),
            new Employee("dev-manager", "Elena Torres", "elena.torres@bank.example", "BranchManager", "Branch Manager", "BR001", "dev-admin"),
            new Employee("dev-teller", "Jordan Lee", "jordan.lee@bank.example", "Teller", "Customer Service Officer", "BR001", "dev-manager"),
            new Employee("dev-teller2", "Aisha Rahman", "aisha.rahman@bank.example", "Teller", "Teller", "BR001", "dev-manager"),
            new Employee("emp-wchen", "Wei Chen", "wei.chen@bank.example", "Teller", "Senior Teller", "BR001", "dev-manager"),
            new Employee("dev-manager2", "Samuel Okafor", "samuel.okafor@bank.example", "BranchManager", "Branch Manager", "BR002", "dev-admin"),
            new Employee("dev-teller3", "Marcus Bell", "marcus.bell@bank.example", "Teller", "Customer Service Officer", "BR002", "dev-manager2"),
            new Employee("emp-fkhan", "Fatima Khan", "fatima.khan@bank.example", "Teller", "Teller", "BR002", "dev-manager2"));

        var month = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        db.BranchTargets.AddRange(
            new BranchTarget("BR001", month, 12, 60, "dev-admin", now),
            new BranchTarget("BR002", month, 10, 45, "dev-admin", now));

        foreach (var account in await accounts.ListAccountsAsync("PendingApproval", cancellationToken))
        {
            var customer = await customers.GetCustomerAsync(account.CustomerId, cancellationToken);
            var type = account.AccountTypeCode.ToLowerInvariant();
            db.Tasks.Add(WorkTask.CreateSystem(
                WorkTaskType.AccountApproval,
                $"Review {type} account application",
                $"{customer?.FullName ?? "A customer"} applied for a {type} account in {account.Currency}. Check their details and approve or decline.",
                account.BranchCode,
                WorkTaskPriority.Normal,
                account.AccountId,
                now.AddHours(6),
                now.AddHours(-3)));
        }

        var reconcile = WorkTask.CreateGeneral("Reconcile cash drawer 2", "Count and balance drawer 2 before the afternoon shift.", "BR001", WorkTaskPriority.Normal, "dev-manager", now.AddHours(2), now.AddHours(-2));
        reconcile.Start("emp-wchen", now.AddMinutes(-25));
        var callback = WorkTask.CreateGeneral("Call back customer about card delivery", "Customer reported their debit card has not arrived. Confirm the address and reorder if needed.", "BR001", WorkTaskPriority.High, "dev-manager", now.AddHours(4), now.AddHours(-1));
        callback.Assign("dev-teller2", now.AddMinutes(-40));
        var report = WorkTask.CreateGeneral("Prepare weekly branch report", null, "BR001", WorkTaskPriority.Low, "dev-manager", now.AddDays(2), now.AddHours(-5));
        var kyc = WorkTask.CreateGeneral("Verify documents for walk-in customer", "Scan and verify ID and proof of address.", "BR002", WorkTaskPriority.Normal, "dev-manager2", now.AddHours(1), now.AddHours(-1));
        kyc.Start("emp-fkhan", now.AddMinutes(-12));
        var vault = WorkTask.CreateGeneral("Morning vault check", null, "BR002", WorkTaskPriority.Normal, "dev-manager2", null, now.AddHours(-6));
        vault.Start("dev-teller3", now.AddHours(-5));
        vault.Complete("dev-teller3", "Vault balanced.", now.AddHours(-4));
        var atm = WorkTask.CreateGeneral("Refill lobby ATM", null, "BR001", WorkTaskPriority.Normal, "dev-manager", null, now.AddHours(-4));
        atm.Start("emp-wchen", now.AddHours(-4));
        atm.Complete("emp-wchen", null, now.AddHours(-3));
        db.Tasks.AddRange(reconcile, callback, report, kyc, vault, atm);

        await db.SaveChangesAsync(cancellationToken);
    }
}
