using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.FundTransfer.Domain;
using Banking.Modules.FundTransfer.Domain.Transfers;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Transfers;

/// <summary>An employee of the source account's branch approves a high-value transfer; it then executes.</summary>
[RequiresPermission(TransferPermissions.Review)]
public sealed record ApproveTransferCommand(Guid TransferId) : ICommand<TransferDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TransferId.ToString();
}

[RequiresPermission(TransferPermissions.Review)]
public sealed record RejectTransferCommand(Guid TransferId, string Reason) : ICommand<TransferDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TransferId.ToString();
}

internal sealed class ApproveTransferHandler(
    ICurrentUser currentUser,
    ITransferRepository transfers,
    ITransferQueries queries,
    TransferExecutor executor,
    IFundTransferUnitOfWork unitOfWork,
    TimeProvider time) : IRequestHandler<ApproveTransferCommand, TransferDto>
{
    public async Task<TransferDto> Handle(ApproveTransferCommand command, CancellationToken cancellationToken)
    {
        var reviewer = currentUser.SubjectId!;
        await unitOfWork.ExecuteAsync(
            async ct =>
            {
                var transfer = await ReviewableTransfer.LoadAsync(transfers, currentUser, command.TransferId, ct);
                transfer.Approve(reviewer, time.GetUtcNow());
                try
                {
                    await executor.ExecuteAsync(transfer, reviewer, limitsAlreadyChecked: true, ct);
                }
                catch (DomainException ex) when (ex.Code is TransferErrors.InsufficientFunds or TransferErrors.AccountNotActive)
                {
                    // Funds were spent, or an account was frozen, while the transfer waited: record the outcome instead
                    // of leaving it approved but unpaid. The refused posting wrote nothing.
                    transfer.Fail(
                        ex.Code == TransferErrors.InsufficientFunds
                            ? "Insufficient funds when the transfer was approved."
                            : "One of the accounts was not active when the transfer was approved.",
                        time.GetUtcNow());
                }

                await unitOfWork.SaveChangesAsync(ct);
                return transfer.Id;
            },
            cancellationToken);
        return (await queries.GetAsync(command.TransferId, cancellationToken))!.Value.Transfer;
    }
}

internal sealed class RejectTransferHandler(
    ICurrentUser currentUser,
    ITransferRepository transfers,
    ITransferQueries queries,
    IFundTransferUnitOfWork unitOfWork,
    TimeProvider time) : IRequestHandler<RejectTransferCommand, TransferDto>
{
    public async Task<TransferDto> Handle(RejectTransferCommand command, CancellationToken cancellationToken)
    {
        var transfer = await ReviewableTransfer.LoadAsync(transfers, currentUser, command.TransferId, cancellationToken);
        transfer.Reject(currentUser.SubjectId!, command.Reason, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await queries.GetAsync(transfer.Id, cancellationToken))!.Value.Transfer;
    }
}

internal static class ReviewableTransfer
{
    public static async Task<Transfer> LoadAsync(ITransferRepository transfers, ICurrentUser currentUser, Guid transferId, CancellationToken cancellationToken)
    {
        var transfer = await transfers.GetByIdAsync(transferId, cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (transfer is null || !TransferAccess.CanServeBranch(scope, transfer.BranchCode))
        {
            throw new NotFoundException("Transfer", transferId);
        }

        return transfer;
    }
}

internal sealed class RejectTransferValidator : AbstractValidator<RejectTransferCommand>
{
    public RejectTransferValidator()
    {
        RuleFor(c => c.TransferId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(Transfer.MaxReasonLength);
    }
}
