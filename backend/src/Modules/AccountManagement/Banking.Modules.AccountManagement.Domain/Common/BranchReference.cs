using System.Text.RegularExpressions;
using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.AccountManagement.Domain.Common;

/// <summary>
/// Reference to the branch that services an account. Branch master data is not owned by this module, so only the
/// code is stored; it is also the unit of branch-level access control.
/// </summary>
public sealed partial record BranchReference
{
    private BranchReference(string code) => Code = code;

    public string Code { get; }

    public static BranchReference From(string? code)
    {
        var normalised = code?.Trim().ToUpperInvariant();
        if (normalised is null || !BranchCode().IsMatch(normalised))
        {
            throw new DomainException("branch.invalid_code", "Branch code must be 3-10 upper-case letters or digits.");
        }

        return new BranchReference(normalised);
    }

    public override string ToString() => Code;

    [GeneratedRegex("^[A-Z0-9]{3,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex BranchCode();
}
