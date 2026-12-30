using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.FundTransfer.Domain.Banks;

/// <summary>A bank reachable through the clearing network. The administrator adds banks and switches them on or off.</summary>
public sealed class PartnerBank
{
    private PartnerBank()
    {
    }

    public PartnerBank(string code, string name, bool isEnabled)
    {
        Code = Guard.NotNullOrWhiteSpace(code, "bank.code_required", "A bank code is required.").Trim().ToUpperInvariant();
        Update(name, isEnabled);
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsEnabled { get; private set; }

    public void Update(string name, bool isEnabled)
    {
        Name = Guard.NotNullOrWhiteSpace(name, "bank.name_required", "A bank name is required.").Trim();
        IsEnabled = isEnabled;
    }
}
