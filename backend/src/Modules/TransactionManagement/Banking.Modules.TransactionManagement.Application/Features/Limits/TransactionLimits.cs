using System.Globalization;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.Limits;

[RequiresPermission(TransactionPermissions.ReadLimits)]
public sealed record GetTransactionLimitsQuery : IQuery<IReadOnlyList<TransactionLimitDto>>;

/// <summary>The administrator changes what one account can move, per transaction and per day.</summary>
[RequiresPermission(TransactionPermissions.ManageLimits)]
public sealed record ChangeTransactionLimitCommand(TransactionType Type, string Currency, decimal PerTransaction, decimal Daily) : ICommand<TransactionLimitDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => $"{Type}:{Currency}";
}

internal sealed class GetTransactionLimitsHandler(ITransactionQueries queries) : IRequestHandler<GetTransactionLimitsQuery, IReadOnlyList<TransactionLimitDto>>
{
    public async Task<IReadOnlyList<TransactionLimitDto>> Handle(GetTransactionLimitsQuery query, CancellationToken cancellationToken) =>
        [.. (await queries.ListLimitsAsync(cancellationToken)).Select(l => l.ToDto())];
}

internal sealed class ChangeTransactionLimitHandler(
    ICurrentUser currentUser, ITransactionStore store, ITransactionUnitOfWork unitOfWork, ICorrelationContext correlation, TimeProvider time)
    : IRequestHandler<ChangeTransactionLimitCommand, TransactionLimitDto>
{
    public Task<TransactionLimitDto> Handle(ChangeTransactionLimitCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteAsync(
            async ct =>
            {
                var limit = await store.GetLimitAsync(command.Type, command.Currency, ct)
                    ?? throw new NotFoundException("Transaction limit", $"{command.Type}:{command.Currency}");
                var now = time.GetUtcNow();
                var actor = currentUser.SubjectId!;
                var details = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{limit.Type} {limit.Currency}: per transaction {limit.PerTransaction:F2} to {command.PerTransaction:F2}, daily {limit.Daily:F2} to {command.Daily:F2}");
                limit.Change(command.PerTransaction, command.Daily, actor, now);
                store.Add(new TransactionAuditLog(TransactionAuditAction.LimitChanged, null, null, actor, details, correlation.CorrelationId, now));
                await unitOfWork.SaveChangesAsync(ct);
                return limit.ToDto();
            },
            cancellationToken);
}

internal static class LimitMapping
{
    public static TransactionLimitDto ToDto(this TransactionLimit l) => new(l.Type.ToString(), l.Currency, l.PerTransaction, l.Daily, l.UpdatedBy, l.UpdatedAtUtc);
}

internal sealed class ChangeTransactionLimitValidator : AbstractValidator<ChangeTransactionLimitCommand>
{
    public ChangeTransactionLimitValidator()
    {
        RuleFor(c => c.Type).Must(TransactionLimit.LimitedTypes.Contains).WithMessage("Limits exist for Deposit, Withdrawal and Transfer.");
        RuleFor(c => c.Currency).CurrencyCode();
        RuleFor(c => c.PerTransaction).MoneyAmount();
        RuleFor(c => c.Daily).MoneyAmount();
        RuleFor(c => c.PerTransaction).LessThanOrEqualTo(c => c.Daily).WithMessage("One transaction cannot exceed the daily limit.");
    }
}
