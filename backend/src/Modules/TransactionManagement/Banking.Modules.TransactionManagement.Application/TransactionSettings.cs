using Banking.BuildingBlocks.Application.Settings;

namespace Banking.Modules.TransactionManagement.Application;

/// <summary>Switches the administrator controls. Limits have their own screen because they differ per currency.</summary>
internal sealed class TransactionSettings : ISettingDefinitionProvider
{
    public const string OwnTransfersEnabled = "transactions.ownTransfers.enabled";

    public IEnumerable<SettingDefinition> GetDefinitions() =>
    [
        SettingDefinition.Boolean(OwnTransfersEnabled, "Transfers", "Transfers between own accounts", "Customers can move money between their own accounts in the same currency.", true, 3),
    ];
}
