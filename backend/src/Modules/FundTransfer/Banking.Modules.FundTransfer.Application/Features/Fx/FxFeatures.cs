using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.FundTransfer.Domain;
using Banking.Modules.FundTransfer.Domain.Fx;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Fx;

/// <summary>The bank's exchange rates against USD, the margin, and whether cross-currency transfers are on.</summary>
[RequiresPermission(TransferPermissions.Read)]
public sealed record GetFxRatesQuery : IQuery<FxRatesDto>;

/// <summary>What <see cref="Amount"/> in <see cref="From"/> converts to in <see cref="To"/> right now.</summary>
[RequiresPermission(TransferPermissions.Read)]
public sealed record GetFxQuoteQuery(string From, string To, decimal Amount) : IQuery<FxQuoteDto>;

[RequiresPermission(SettingsPermissions.Manage)]
public sealed record SetFxRateCommand(string Currency, decimal UnitsPerBase) : ICommand<FxRateDto>;

internal sealed class GetFxRatesHandler(IExchangeRateRepository rates, IBankSettings settings) : IRequestHandler<GetFxRatesQuery, FxRatesDto>
{
    public async Task<FxRatesDto> Handle(GetFxRatesQuery query, CancellationToken cancellationToken) =>
        new(
            ExchangeRate.BaseCurrency,
            await settings.GetDecimalAsync(FundTransferSettings.FxSpreadPercent, cancellationToken),
            await settings.GetBooleanAsync(FundTransferSettings.FxEnabled, cancellationToken),
            (await rates.ListAsync(cancellationToken)).Select(FxMapping.ToDto).ToList());
}

internal sealed class GetFxQuoteHandler(FxQuoter quoter, TimeProvider time) : IRequestHandler<GetFxQuoteQuery, FxQuoteDto>
{
    public async Task<FxQuoteDto> Handle(GetFxQuoteQuery query, CancellationToken cancellationToken)
    {
        var c = await quoter.QuoteAsync(query.From, query.To, query.Amount, cancellationToken);
        return new FxQuoteDto(c.FromCurrency, c.ToCurrency, c.Amount, c.MidRate, c.Rate, c.ConvertedAmount, c.SpreadPercent, time.GetUtcNow());
    }
}

internal sealed class SetFxRateHandler(
    IExchangeRateRepository rates,
    IFundTransferUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider time) : IRequestHandler<SetFxRateCommand, FxRateDto>
{
    public async Task<FxRateDto> Handle(SetFxRateCommand command, CancellationToken cancellationToken)
    {
        var currency = command.Currency.ToUpperInvariant();
        var rate = await rates.GetAsync(currency, cancellationToken);
        if (rate is null)
        {
            if (!SupportedCurrencies.All.Contains(currency))
            {
                throw new DomainException(FxErrors.InvalidRate, $"The bank does not hold {currency}.");
            }

            rate = new ExchangeRate(currency, command.UnitsPerBase, currentUser.SubjectId!, time.GetUtcNow());
            rates.Add(rate);
        }
        else
        {
            rate.Set(command.UnitsPerBase, currentUser.SubjectId!, time.GetUtcNow());
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return FxMapping.ToDto(rate);
    }
}

internal static class FxMapping
{
    public static FxRateDto ToDto(ExchangeRate r) => new(r.Currency, r.UnitsPerBase, r.UpdatedBy, r.UpdatedAtUtc);
}

/// <summary>Currencies the bank holds accounts in.</summary>
internal static class SupportedCurrencies
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { "USD", "EUR", "GBP", "INR" };
}

internal sealed class GetFxQuoteValidator : AbstractValidator<GetFxQuoteQuery>
{
    public GetFxQuoteValidator()
    {
        RuleFor(q => q.From).NotEmpty().Must(c => SupportedCurrencies.All.Contains(c?.ToUpperInvariant() ?? "")).WithMessage("Choose USD, EUR, GBP or INR.");
        RuleFor(q => q.To).NotEmpty().Must(c => SupportedCurrencies.All.Contains(c?.ToUpperInvariant() ?? "")).WithMessage("Choose USD, EUR, GBP or INR.");
        RuleFor(q => q.Amount).GreaterThan(0).LessThanOrEqualTo(MoneyRules.MaximumAmount)
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Amount can have at most two decimal places.");
    }
}

internal sealed class SetFxRateValidator : AbstractValidator<SetFxRateCommand>
{
    public SetFxRateValidator()
    {
        RuleFor(c => c.Currency).NotEmpty().Length(3);
        RuleFor(c => c.UnitsPerBase).GreaterThan(0).LessThanOrEqualTo(ExchangeRate.MaxUnitsPerBase)
            .Must(a => decimal.Round(a, 6) == a).WithMessage("Use at most six decimals.");
    }
}
