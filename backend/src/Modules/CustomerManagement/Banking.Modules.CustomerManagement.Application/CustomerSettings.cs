using Banking.BuildingBlocks.Application.Settings;

namespace Banking.Modules.CustomerManagement.Application;

/// <summary>Customer policies the administrator controls.</summary>
internal sealed class CustomerSettings : ISettingDefinitionProvider
{
    /// <summary>
    /// Off: a complete profile is enough to apply for an account, and approving the first account verifies and
    /// activates the customer. On: only customers with an approved onboarding application and valid KYC may do so.
    /// </summary>
    public const string RequireOnboarding = "customers.onboarding.required";

    public IEnumerable<SettingDefinition> GetDefinitions() =>
    [
        SettingDefinition.Boolean(
            RequireOnboarding, "Customers", "Onboarding before first account",
            "Customers need an approved onboarding application and verified documents before they can open an account. When off, approving their first account verifies them.", false, 1),
    ];
}
