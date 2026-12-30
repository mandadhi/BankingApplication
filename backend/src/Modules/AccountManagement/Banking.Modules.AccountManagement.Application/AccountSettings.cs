using Banking.BuildingBlocks.Application.Settings;

namespace Banking.Modules.AccountManagement.Application;

/// <summary>Account-opening switches the administrator controls.</summary>
internal sealed class AccountSettings : ISettingDefinitionProvider
{
    public const string ApplicationsEnabled = "accounts.applications.enabled";
    public const string MaxPendingApplications = "accounts.maxPendingApplications";

    public IEnumerable<SettingDefinition> GetDefinitions() =>
    [
        SettingDefinition.Boolean(ApplicationsEnabled, "Accounts", "Online account applications", "Customers can apply for new accounts online. Staff can still open accounts at the branch.", true, 1),
        SettingDefinition.Integer(MaxPendingApplications, "Accounts", "Applications under review per customer", "How many applications one customer can have waiting at the same time.", 3, 1, 10, "applications", 2),
    ];
}
