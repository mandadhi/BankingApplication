namespace Banking.Modules.AccountManagement.Infrastructure.Integrations;

/// <summary>Bound from <c>Modules:AccountManagement:Integrations</c>.</summary>
public sealed class AccountIntegrationOptions
{
    public const string SectionName = "Modules:AccountManagement:Integrations";

    /// <summary><c>Module</c> (default: Customer Management module), <c>Unavailable</c> (fail closed) or <c>Synthetic</c> (Development only).</summary>
    public IntegrationMode CustomerVerification { get; set; } = IntegrationMode.Module;

    /// <summary><c>Module</c> (default: Fund Transfer ledger), <c>Unavailable</c> (fail closed) or <c>Synthetic</c> (Development only).</summary>
    public IntegrationMode BalanceProvider { get; set; } = IntegrationMode.Module;

    /// <summary>Customers the synthetic verifier treats as existing and eligible.</summary>
    public List<Guid> SyntheticCustomerIds { get; set; } = [];
}

public enum IntegrationMode
{
    Unavailable = 0,
    Synthetic = 1,

    /// <summary>Backed by the owning platform module through its public contract.</summary>
    Module = 2,
}
