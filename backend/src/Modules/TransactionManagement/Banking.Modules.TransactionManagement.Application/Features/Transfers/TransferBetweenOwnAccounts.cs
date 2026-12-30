using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.Transfers;

/// <summary>
/// A customer moves money between two of their own accounts in the same currency. Paying someone else, or converting
/// currency, goes through Fund Transfer, which adds beneficiary checks, exchange rates and high-value reviews.
/// </summary>
[RequiresPermission(TransactionPermissions.Transfer)]
public sealed record TransferCommand(Guid SourceAccountId, Guid DestinationAccountId, decimal Amount, string Currency, string? Description, string? IdempotencyKey)
    : ICommand<TransactionResult>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => SourceAccountId.ToString();
}

internal sealed class TransferHandler(ICurrentUser currentUser, IAccountModuleApi accounts, IBankSettings settings, MoneyMovement money)
    : IRequestHandler<TransferCommand, TransactionResult>
{
    public async Task<TransactionResult> Handle(TransferCommand command, CancellationToken cancellationToken)
    {
        if (!await settings.GetBooleanAsync(TransactionSettings.OwnTransfersEnabled, cancellationToken))
        {
            throw new DomainException(TransactionErrors.TransfersDisabled, "Transfers between own accounts are switched off right now. Please try again later.");
        }

        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var source = await TransactionAccess.RequireAsync(accounts, command.SourceAccountId, a => TransactionAccess.Owns(scope, a), cancellationToken);
        var destination = await TransactionAccess.RequireAsync(accounts, command.DestinationAccountId, a => TransactionAccess.Owns(scope, a), cancellationToken);
        if (source.Currency != destination.Currency)
        {
            throw new DomainException(TransactionErrors.CurrencyMismatch, "Both accounts must hold the same currency. Use Send money to convert between currencies.");
        }

        var draft = new TransactionDraft(
            TransactionType.Transfer, TransactionChannel.Online, source.ToParty(), destination.ToParty(), command.Amount, command.Currency, command.Description, currentUser.SubjectId!);
        return await money.ExecuteAsync(draft, command.IdempotencyKey!, cancellationToken);
    }
}

internal sealed class TransferValidator : AbstractValidator<TransferCommand>
{
    public TransferValidator()
    {
        RuleFor(c => c.SourceAccountId).NotEmpty();
        RuleFor(c => c.DestinationAccountId).NotEmpty().NotEqual(c => c.SourceAccountId).WithMessage("Choose two different accounts.");
        RuleFor(c => c.Amount).MoneyAmount();
        RuleFor(c => c.Currency).CurrencyCode();
        RuleFor(c => c.Description).TransactionDescription();
        RuleFor(c => c.IdempotencyKey).IdempotencyKey();
    }
}
