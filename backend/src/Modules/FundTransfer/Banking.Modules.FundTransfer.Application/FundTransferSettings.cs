using Banking.BuildingBlocks.Application.Settings;

namespace Banking.Modules.FundTransfer.Application;

/// <summary>Transfer and foreign-exchange switches the administrator controls. Defaults come from configuration.</summary>
internal sealed class FundTransferSettings(FundTransferOptions options) : ISettingDefinitionProvider
{
    public const string InternalEnabled = "transfers.internal.enabled";
    public const string InterbankEnabled = "transfers.interbank.enabled";
    public const string ReviewThreshold = "transfers.reviewThreshold";
    public const string ClearingDelaySeconds = "transfers.clearingDelaySeconds";
    public const string FxEnabled = "fx.enabled";
    public const string FxSpreadPercent = "fx.spreadPercent";

    public IEnumerable<SettingDefinition> GetDefinitions() =>
    [
        SettingDefinition.Boolean(InternalEnabled, "Transfers", "Transfers within the bank", "Customers can send money to other accounts in this bank.", true, 1),
        SettingDefinition.Boolean(InterbankEnabled, "Transfers", "Transfers to other banks", "Customers can send money to partner banks through the clearing network.", true, 2),
        SettingDefinition.Decimal(ReviewThreshold, "Transfers", "Review above", "Transfers above this amount wait for an employee to approve them. Applies in the sending account's currency.", options.ReviewThreshold, 0m, 1_000_000_000m, "amount", 3),
        SettingDefinition.Integer(ClearingDelaySeconds, "Transfers", "Clearing time", "How long the test clearing network takes to settle a transfer to another bank.", (int)Math.Clamp(options.ClearingDelay.TotalSeconds, 1, 3600), 1, 3600, "seconds", 5),
        SettingDefinition.Boolean(FxEnabled, "Foreign exchange", "Cross-currency transfers", "Allow transfers between different currencies at the bank's exchange rates.", true, 1),
        SettingDefinition.Decimal(FxSpreadPercent, "Foreign exchange", "Exchange margin", "The bank's margin, taken off the rate on every conversion.", 0.5m, 0m, 10m, "%", 2),
    ];
}
