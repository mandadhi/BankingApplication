using Banking.BuildingBlocks.Application.Settings;

namespace Banking.Modules.Operations.Application;

/// <summary>Service targets for the tasks the system opens automatically.</summary>
internal sealed class OperationsSettings : ISettingDefinitionProvider
{
    public const string AccountApprovalDueHours = "operations.accountApprovalDueHours";
    public const string TransferReviewDueHours = "operations.transferReviewDueHours";

    public IEnumerable<SettingDefinition> GetDefinitions() =>
    [
        SettingDefinition.Integer(AccountApprovalDueHours, "Operations", "Account review due within", "Deadline set on the task opened for each new account application.", 24, 1, 720, "hours", 1),
        SettingDefinition.Integer(TransferReviewDueHours, "Operations", "Transfer review due within", "Deadline set on the task opened for each high-value transfer.", 2, 1, 168, "hours", 2),
    ];
}
