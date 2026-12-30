using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.FundTransfer.Domain;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Banking.Modules.TransactionManagement.Contracts.Services;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Transfers;

/// <summary>
/// A customer sends money from one of their own accounts, within the bank (to a 12-digit account number) or to
/// another bank, in the same or another currency. High-value transfers wait for an employee's review; others execute
/// immediately. <see cref="DestinationCurrency"/> applies to interbank transfers; internal transfers use the
/// beneficiary account's currency.
/// </summary>
[RequiresPermission(TransferPermissions.Initiate)]
public sealed record CreateTransferCommand(
    Guid SourceAccountId,
    TransferType Type,
    decimal Amount,
    string? Remarks,
    string? DestinationAccountNumber,
    string? BeneficiaryName,
    string? BeneficiaryAccountNumber,
    string? BankCode,
    string? DestinationCurrency = null) : ICommand<TransferDto>;

internal sealed class CreateTransferHandler(
    ICurrentUser currentUser,
    IAccountModuleApi accounts,
    ICustomerModuleApi customers,
    ITransactionModuleApi transactions,
    ITransferRepository transfers,
    ITransferQueries queries,
    TransferExecutor executor,
    IFundTransferUnitOfWork unitOfWork,
    IPartnerBankRepository banks,
    FxQuoter fx,
    IBankSettings settings,
    TimeProvider time) : IRequestHandler<CreateTransferCommand, TransferDto>
{
    public async Task<TransferDto> Handle(CreateTransferCommand command, CancellationToken cancellationToken)
    {
        var (switchKey, code, label) = command.Type == TransferType.Internal
            ? (FundTransferSettings.InternalEnabled, TransferErrors.InternalDisabled, "Transfers within the bank")
            : (FundTransferSettings.InterbankEnabled, TransferErrors.InterbankDisabled, "Transfers to other banks");
        if (!await settings.GetBooleanAsync(switchKey, cancellationToken))
        {
            throw new DomainException(code, $"{label} are switched off right now. Please try again later.");
        }

        var reviewThreshold = await settings.GetDecimalAsync(FundTransferSettings.ReviewThreshold, cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var source = await accounts.GetAccountStatusAsync(command.SourceAccountId, cancellationToken);
        if (source is null || scope.CustomerId != source.CustomerId)
        {
            throw new NotFoundException("Account", command.SourceAccountId);
        }

        if (!source.CanTransact)
        {
            throw new DomainException(TransferErrors.SourceNotActive, "Money can only be sent from an active account.");
        }

        var requiresReview = command.Amount > reviewThreshold;
        var origin = new TransferSource(source.AccountId, source.CustomerId, source.MaskedAccountNumber, source.BranchCode, source.Currency);
        var actor = currentUser.SubjectId!;
        var transferId = await unitOfWork.ExecuteAsync(
            async ct =>
            {
                var now = time.GetUtcNow();
                await EnsureAffordableAsync(command.Amount, source, now, ct);
                var transfer = command.Type == TransferType.Internal
                    ? await CreateInternalAsync(command, origin, requiresReview, actor, now, ct)
                    : await CreateInterbankAsync(command, origin, requiresReview, actor, now, ct);
                if (!requiresReview)
                {
                    await executor.ExecuteAsync(transfer, actor, limitsAlreadyChecked: false, ct);
                }

                transfers.Add(transfer);
                await unitOfWork.SaveChangesAsync(ct);
                return transfer.Id;
            },
            cancellationToken);
        return (await queries.GetAsync(transferId, cancellationToken))!.Value.Transfer;
    }

    /// <summary>
    /// Early answer for the customer, and the only limit check for transfers that wait for review. The ledger checks
    /// limits and funds again, with the account locked, when it moves the money.
    /// </summary>
    private async Task EnsureAffordableAsync(decimal amount, AccountStatusSnapshot source, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var allowance = await transactions.GetTransferAllowanceAsync(source.AccountId, source.Currency, cancellationToken);
        if (amount > allowance.PerTransaction)
        {
            throw new DomainException(TransferErrors.DailyLimitExceeded, $"The limit for one transfer is {allowance.PerTransaction:N2} {source.Currency}.");
        }

        var startOfDay = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var sentToday = allowance.UsedToday + await transfers.SumPendingReviewSinceAsync(source.AccountId, startOfDay, cancellationToken);
        if (sentToday + amount > allowance.Daily)
        {
            throw new DomainException(
                TransferErrors.DailyLimitExceeded,
                $"This transfer would exceed the daily limit of {allowance.Daily:N2} {source.Currency}. You can still send {Math.Max(0, allowance.Daily - sentToday):N2} today.");
        }

        var balance = (await transactions.GetBalanceAsync(source.AccountId, cancellationToken))?.Balance ?? 0m;
        if (balance < amount)
        {
            throw new DomainException(TransferErrors.InsufficientFunds, "The account does not have enough funds for this transfer.");
        }
    }

    private async Task<Transfer> CreateInternalAsync(CreateTransferCommand command, TransferSource origin, bool requiresReview, string actor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var destination = await accounts.FindByAccountNumberAsync(command.DestinationAccountNumber!, cancellationToken);
        if (destination is not { CanTransact: true })
        {
            throw new DomainException(TransferErrors.BeneficiaryNotFound, "No active account with that number was found in this bank.");
        }

        var conversion = await fx.QuoteAsync(origin.Currency, destination.Currency, command.Amount, cancellationToken);
        var holder = await customers.GetCustomerAsync(destination.CustomerId, cancellationToken);
        return Transfer.CreateInternal(
            origin, destination.AccountId, destination.CustomerId, destination.BranchCode, destination.MaskedAccountNumber,
            holder?.DisplayName, conversion, command.Remarks, requiresReview, actor, now);
    }

    private async Task<Transfer> CreateInterbankAsync(CreateTransferCommand command, TransferSource origin, bool requiresReview, string actor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var bank = await banks.GetAsync(command.BankCode!.Trim().ToUpperInvariant(), cancellationToken);
        if (bank is not { IsEnabled: true })
        {
            throw new DomainException(TransferErrors.UnknownBank, "The receiving bank is not reachable through our clearing network.");
        }

        var conversion = await fx.QuoteAsync(origin.Currency, command.DestinationCurrency ?? origin.Currency, command.Amount, cancellationToken);
        return Transfer.CreateInterbank(
            origin, command.BeneficiaryName!, command.BeneficiaryAccountNumber!, bank.Code, bank.Name,
            conversion, command.Remarks, requiresReview, actor, now);
    }
}

internal sealed class CreateTransferValidator : AbstractValidator<CreateTransferCommand>
{
    public CreateTransferValidator()
    {
        RuleFor(c => c.SourceAccountId).NotEmpty();
        RuleFor(c => c.Type).IsInEnum();
        RuleFor(c => c.Amount).GreaterThan(0).LessThanOrEqualTo(MoneyRules.MaximumAmount)
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Amount can have at most two decimal places.");
        RuleFor(c => c.Remarks).MaximumLength(Transfer.MaxRemarksLength);
        When(c => c.Type == TransferType.Internal, () =>
            RuleFor(c => c.DestinationAccountNumber).NotEmpty().Matches("^[0-9]{12}$").WithMessage("Enter the 12-digit account number."));
        When(c => c.Type == TransferType.Interbank, () =>
        {
            RuleFor(c => c.BeneficiaryName).NotEmpty().MaximumLength(100);
            RuleFor(c => c.BeneficiaryAccountNumber).NotEmpty().Matches("^[A-Za-z0-9]{6,34}$").WithMessage("Enter the beneficiary's account number (6-34 letters or digits).");
            RuleFor(c => c.BankCode).NotEmpty().MaximumLength(11);
            RuleFor(c => c.DestinationCurrency).Must(c => c is null || Fx.SupportedCurrencies.All.Contains(c.ToUpperInvariant()))
                .WithMessage("Choose USD, EUR, GBP or INR.");
        });
    }
}
