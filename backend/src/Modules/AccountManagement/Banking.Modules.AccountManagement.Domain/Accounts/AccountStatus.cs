namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>
/// Account lifecycle. Values are persisted; never renumber.
/// PendingApproval → Active | Rejected; Active ⇄ Frozen; Active | Frozen → Closed. Closed and Rejected are terminal.
/// </summary>
public enum AccountStatus
{
    PendingApproval = 1,
    Active = 2,
    Frozen = 3,
    Closed = 4,
    Rejected = 5,
}

public static class AccountStatusRules
{
    private static readonly Dictionary<AccountStatus, AccountStatus[]> AllowedTransitions = new()
    {
        [AccountStatus.PendingApproval] = [AccountStatus.Active, AccountStatus.Rejected],
        [AccountStatus.Active] = [AccountStatus.Frozen, AccountStatus.Closed],
        [AccountStatus.Frozen] = [AccountStatus.Active, AccountStatus.Closed],
        [AccountStatus.Closed] = [],
        [AccountStatus.Rejected] = [],
    };

    public static bool CanTransition(AccountStatus from, AccountStatus to) => AllowedTransitions[from].Contains(to);

    public static bool IsTerminal(AccountStatus status) => AllowedTransitions[status].Length == 0;
}
