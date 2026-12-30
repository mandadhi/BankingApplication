namespace Banking.Modules.FundTransfer.Application;

/// <summary>Bound from <c>Modules:FundTransfer</c> by the module's infrastructure.</summary>
public sealed class FundTransferOptions
{
    public const string SectionName = "Modules:FundTransfer";

    /// <summary>Transfers above this amount (in the account currency) wait for an employee's review.</summary>
    public decimal ReviewThreshold { get; set; } = 10_000m;

    /// <summary>How long the clearing network takes to settle an interbank transfer.</summary>
    public TimeSpan ClearingDelay { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The clearing network. <c>Synthetic</c> (Development only) settles everything after <see cref="ClearingDelay"/>
    /// and returns transfers to account numbers ending in 0000; <c>Unavailable</c> leaves interbank transfers in
    /// Processing until a real network adapter exists.
    /// </summary>
    public string ClearingNetwork { get; set; } = "Unavailable";

    /// <summary>Banks reachable through the clearing network.</summary>
    public List<PartnerBankOption> PartnerBanks { get; set; } = [];
}

public sealed class PartnerBankOption
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}
