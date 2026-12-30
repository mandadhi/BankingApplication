using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.Reversals;

/// <summary>
/// A branch manager undoes a completed transaction of their branch by posting compensating entries. Needs no
/// idempotency key: a transaction can only be reversed once.
/// </summary>
[RequiresPermission(TransactionPermissions.Reverse)]
public sealed record ReverseTransactionCommand(Guid TransactionId, string Reason) : ICommand<TransactionResult>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TransactionId.ToString();
}

internal sealed class ReverseTransactionHandler(
    ICurrentUser currentUser, ITransactionUnitOfWork unitOfWork, TransactionProcessor processor, ICorrelationContext correlation)
    : IRequestHandler<ReverseTransactionCommand, TransactionResult>
{
    public async Task<TransactionResult> Handle(ReverseTransactionCommand command, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var actor = currentUser.SubjectId!;

        void Guard(FinancialTransaction original)
        {
            if (!TransactionAccess.CanServe(scope, original))
            {
                throw new NotFoundException("Transaction", command.TransactionId);
            }

            original.EnsureReversibleBy(actor);
        }

        try
        {
            var reversal = await unitOfWork.ExecuteAsync(
                ct => processor.ReverseAsync(command.TransactionId, TransactionType.Reversal, command.Reason.Trim(), actor, correlation.CorrelationId, Guard, ct),
                cancellationToken);
            return new TransactionResult(TransactionDto.From(reversal, scope), Replayed: false);
        }
        catch (DomainException ex) when (ex.Code == TransactionErrors.AlreadyReversed)
        {
            throw new ConflictException(ex.Code, ex.Message);
        }
    }
}

internal sealed class ReverseTransactionValidator : AbstractValidator<ReverseTransactionCommand>
{
    public ReverseTransactionValidator()
    {
        RuleFor(c => c.TransactionId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(TransactionReversal.MaxReasonLength);
    }
}
