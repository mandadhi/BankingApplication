using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Banking.Modules.AccountManagement.Domain.Common;

namespace AccountManagement.Domain.Tests;

/// <summary>Test data builder: valid defaults, override only what a test is about.</summary>
internal sealed class BankAccountBuilder
{
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    private AccountType _type = new("SAVINGS", "Savings Account", AccountCategory.Savings, isActive: true);
    private string _requestedBy = "maker-1";
    private string _currency = "USD";
    private AccountStatus _targetStatus = AccountStatus.PendingApproval;

    public BankAccountBuilder WithType(AccountType type)
    {
        _type = type;
        return this;
    }

    public BankAccountBuilder RequestedBy(string subject)
    {
        _requestedBy = subject;
        return this;
    }

    public BankAccountBuilder InCurrency(string currency)
    {
        _currency = currency;
        return this;
    }

    public BankAccountBuilder InStatus(AccountStatus status)
    {
        _targetStatus = status;
        return this;
    }

    public BankAccount Build()
    {
        var account = BankAccount.Open(
            AccountId.New(),
            AccountIdentifier.FromSequence(10_000_000_001),
            CustomerId.From(Guid.NewGuid()),
            _type,
            Currency.From(_currency),
            BranchReference.From("BR001"),
            _requestedBy,
            Now);

        switch (_targetStatus)
        {
            case AccountStatus.Active:
                account.Activate("checker-1", Now.AddMinutes(1));
                break;
            case AccountStatus.Frozen:
                account.Activate("checker-1", Now.AddMinutes(1));
                account.Freeze("Fraud review", "checker-1", Now.AddMinutes(2));
                break;
            case AccountStatus.Rejected:
                account.Reject("Incomplete KYC", "checker-1", Now.AddMinutes(1));
                break;
            case AccountStatus.Closed:
                account.Activate("checker-1", Now.AddMinutes(1));
                account.Close("Customer request", "checker-1", ZeroBalance(account), Now.AddMinutes(2));
                break;
        }

        account.ClearDomainEvents();
        return account;
    }

    public static AccountBalanceReference ZeroBalance(BankAccount account) => Balance(account, 0m);

    public static AccountBalanceReference Balance(BankAccount account, decimal amount) =>
        new(account.Id, new Money(amount, account.Currency), new Money(amount, account.Currency), Now, "test");
}
