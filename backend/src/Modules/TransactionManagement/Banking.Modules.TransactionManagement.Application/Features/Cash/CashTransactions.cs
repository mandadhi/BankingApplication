using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.Cash;

/// <summary>An employee pays cash into an account of their branch.</summary>
[RequiresPermission(TransactionPermissions.PostCash)]
public sealed record DepositCommand(Guid AccountId, decimal Amount, string Currency, string? Description, string? IdempotencyKey) : ICommand<TransactionResult>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

/// <summary>An employee pays cash out of an account of their branch.</summary>
[RequiresPermission(TransactionPermissions.PostCash)]
public sealed record WithdrawCommand(Guid AccountId, decimal Amount, string Currency, string? Description, string? IdempotencyKey) : ICommand<TransactionResult>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

internal sealed class DepositHandler(ICurrentUser currentUser, IAccountModuleApi accounts, MoneyMovement money) : IRequestHandler<DepositCommand, TransactionResult>
{
    public async Task<TransactionResult> Handle(DepositCommand command, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var account = await TransactionAccess.RequireAsync(accounts, command.AccountId, a => TransactionAccess.CanServe(scope, a), cancellationToken);
        var draft = new TransactionDraft(
            TransactionType.Deposit, TransactionChannel.Branch, null, account.ToParty(), command.Amount, command.Currency, command.Description, currentUser.SubjectId!);
        return await money.ExecuteAsync(draft, command.IdempotencyKey!, cancellationToken);
    }
}

internal sealed class WithdrawHandler(ICurrentUser currentUser, IAccountModuleApi accounts, MoneyMovement money) : IRequestHandler<WithdrawCommand, TransactionResult>
{
    public async Task<TransactionResult> Handle(WithdrawCommand command, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var account = await TransactionAccess.RequireAsync(accounts, command.AccountId, a => TransactionAccess.CanServe(scope, a), cancellationToken);
        var draft = new TransactionDraft(
            TransactionType.Withdrawal, TransactionChannel.Branch, account.ToParty(), null, command.Amount, command.Currency, command.Description, currentUser.SubjectId!);
        return await money.ExecuteAsync(draft, command.IdempotencyKey!, cancellationToken);
    }
}

internal sealed class DepositValidator : AbstractValidator<DepositCommand>
{
    public DepositValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Amount).MoneyAmount();
        RuleFor(c => c.Currency).CurrencyCode();
        RuleFor(c => c.Description).TransactionDescription();
        RuleFor(c => c.IdempotencyKey).IdempotencyKey();
    }
}

internal sealed class WithdrawValidator : AbstractValidator<WithdrawCommand>
{
    public WithdrawValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Amount).MoneyAmount();
        RuleFor(c => c.Currency).CurrencyCode();
        RuleFor(c => c.Description).TransactionDescription();
        RuleFor(c => c.IdempotencyKey).IdempotencyKey();
    }
}
