using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Configurations;

/// <summary>Value converters for strongly typed identifiers and value objects.</summary>
internal static class Converters
{
    public static readonly ValueConverter<AccountId, Guid> AccountId = new(id => id.Value, value => new AccountId(value));
    public static readonly ValueConverter<CustomerId, Guid> CustomerId = new(id => id.Value, value => new CustomerId(value));
    public static readonly ValueConverter<AccountIdentifier, string> AccountNumber = new(n => n.Value, value => AccountIdentifier.Parse(value));
    public static readonly ValueConverter<Currency, string> Currency = new(c => c.Code, value => Domain.Common.Currency.From(value));
    public static readonly ValueConverter<BranchReference, string> Branch = new(b => b.Code, value => BranchReference.From(value));
}
