using System.Security.Cryptography;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;

namespace Banking.Modules.AccountManagement.Infrastructure.Integrations;

/// <summary>Default until a Ledger module exists: balance reads fail with HTTP 503.</summary>
internal sealed class UnavailableAccountBalanceProvider : IAccountBalanceProvider
{
    public Task<AccountBalanceReference> GetBalanceAsync(AccountId accountId, Currency currency, CancellationToken cancellationToken) =>
        throw new DependencyUnavailableException("Ledger", "Account balances are not available.");
}

/// <summary>
/// Development only. Returns a deterministic, clearly labelled synthetic balance derived from the account id so the
/// UI and contracts can be exercised. It is not money and is never persisted.
/// </summary>
internal sealed class SyntheticAccountBalanceProvider(TimeProvider time) : IAccountBalanceProvider
{
    public const string SourceName = "synthetic";

    public Task<AccountBalanceReference> GetBalanceAsync(AccountId accountId, Currency currency, CancellationToken cancellationToken)
    {
        var hash = SHA256.HashData(accountId.Value.ToByteArray());
        var cents = BitConverter.ToUInt32(hash, 0) % 2_500_000u;
        var ledger = new Money(cents / 100m, currency);
        var available = new Money(Math.Max(0m, ledger.Amount - 50m), currency);
        return Task.FromResult(new AccountBalanceReference(accountId, ledger, available, time.GetUtcNow(), SourceName));
    }
}
