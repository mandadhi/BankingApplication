using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Domain.Fx;

namespace Banking.Modules.FundTransfer.Application.Services;

/// <summary>Prices conversions with the administrator's rates and margin. Same-currency amounts pass through.</summary>
internal sealed class FxQuoter(IExchangeRateRepository rates, IBankSettings settings)
{
    public async Task<CurrencyConversion> QuoteAsync(string from, string to, decimal amount, CancellationToken cancellationToken)
    {
        from = from.ToUpperInvariant();
        to = to.ToUpperInvariant();
        if (from == to)
        {
            return CurrencyConversion.Calculate(from, to, amount, 1m, 1m, 0m);
        }

        if (!await settings.GetBooleanAsync(FundTransferSettings.FxEnabled, cancellationToken))
        {
            throw new DomainException(FxErrors.Disabled, "Transfers between different currencies are switched off right now.");
        }

        var all = await rates.ListAsync(cancellationToken);
        var fromRate = all.FirstOrDefault(r => r.Currency == from)?.UnitsPerBase
            ?? throw new DomainException(FxErrors.RateUnavailable, $"No exchange rate is set for {from}.");
        var toRate = all.FirstOrDefault(r => r.Currency == to)?.UnitsPerBase
            ?? throw new DomainException(FxErrors.RateUnavailable, $"No exchange rate is set for {to}.");
        var spread = await settings.GetDecimalAsync(FundTransferSettings.FxSpreadPercent, cancellationToken);
        return CurrencyConversion.Calculate(from, to, amount, fromRate, toRate, spread);
    }
}
