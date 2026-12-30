using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Features.Ledger;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Cash;

/// <summary>A teller posts cash paid in at the counter to an account of their branch.</summary>
[RequiresPermission(TransferPermissions.PostCash)]
public sealed record PostCashDepositCommand(Guid AccountId, decimal Amount, string? Narrative) : ICommand<LedgerEntryDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

/// <summary>A teller pays out cash from an account of their branch.</summary>
[RequiresPermission(TransferPermissions.PostCash)]
public sealed record PostCashWithdrawalCommand(Guid AccountId, decimal Amount, string? Narrative) : ICommand<LedgerEntryDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

internal sealed class CashDesk(ICurrentUser currentUser, IAccountModuleApi accounts, IMoneyLedger ledger, IFundTransferUnitOfWork unitOfWork)
{
    public async Task<LedgerEntryDto> PostAsync(Guid accountId, decimal amount, string? narrative, bool deposit, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAccountStatusAsync(accountId, cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (account is null || !TransferAccess.CanServeBranch(scope, account.BranchCode))
        {
            throw new NotFoundException("Account", accountId);
        }

        var text = string.IsNullOrWhiteSpace(narrative)
            ? $"Cash {(deposit ? "deposit" : "withdrawal")} at {account.BranchCode}"
            : narrative.Trim();
        var request = deposit
            ? new LedgerPostingRequest(LedgerPostingKind.CashDeposit, null, accountId, amount, account.Currency, currentUser.SubjectId!)
            : new LedgerPostingRequest(LedgerPostingKind.CashWithdrawal, accountId, null, amount, account.Currency, currentUser.SubjectId!);
        var receipt = await unitOfWork.ExecuteAsync(
            ct => ledger.PostAsync(request with { Description = text, DebitText = text, CreditText = text }, ct), cancellationToken);
        return receipt.CustomerEntries[0].ToDto();
    }
}

internal sealed class PostCashDepositHandler(CashDesk desk) : IRequestHandler<PostCashDepositCommand, LedgerEntryDto>
{
    public Task<LedgerEntryDto> Handle(PostCashDepositCommand command, CancellationToken cancellationToken) =>
        desk.PostAsync(command.AccountId, command.Amount, command.Narrative, deposit: true, cancellationToken);
}

internal sealed class PostCashWithdrawalHandler(CashDesk desk) : IRequestHandler<PostCashWithdrawalCommand, LedgerEntryDto>
{
    public Task<LedgerEntryDto> Handle(PostCashWithdrawalCommand command, CancellationToken cancellationToken) =>
        desk.PostAsync(command.AccountId, command.Amount, command.Narrative, deposit: false, cancellationToken);
}

internal sealed class PostCashDepositValidator : AbstractValidator<PostCashDepositCommand>
{
    public PostCashDepositValidator() => CashRules.Apply(this, c => c.AccountId, c => c.Amount, c => c.Narrative);
}

internal sealed class PostCashWithdrawalValidator : AbstractValidator<PostCashWithdrawalCommand>
{
    public PostCashWithdrawalValidator() => CashRules.Apply(this, c => c.AccountId, c => c.Amount, c => c.Narrative);
}

internal static class CashRules
{
    /// <summary>Counter transactions above this need a different channel (and anti-money-laundering checks).</summary>
    public const decimal MaximumCashAmount = 1_000_000m;

    public const int MaxNarrativeLength = 200;

    public static void Apply<T>(AbstractValidator<T> v, System.Linq.Expressions.Expression<Func<T, Guid>> account, System.Linq.Expressions.Expression<Func<T, decimal>> amount, System.Linq.Expressions.Expression<Func<T, string?>> narrative)
    {
        v.RuleFor(account).NotEmpty();
        v.RuleFor(amount).GreaterThan(0).LessThanOrEqualTo(MaximumCashAmount)
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Amount can have at most two decimal places.");
        v.RuleFor(narrative).MaximumLength(MaxNarrativeLength);
    }
}
