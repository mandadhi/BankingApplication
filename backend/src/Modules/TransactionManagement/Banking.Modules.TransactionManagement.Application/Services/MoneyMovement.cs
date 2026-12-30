using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.Services;

/// <summary>Runs a user's deposit, withdrawal or transfer with an idempotency key and turns a refusal into an error.</summary>
internal sealed class MoneyMovement(ITransactionUnitOfWork unitOfWork, TransactionProcessor processor, ICurrentUser currentUser, ICorrelationContext correlation)
{
    public async Task<TransactionResult> ExecuteAsync(TransactionDraft draft, string idempotencyKey, CancellationToken cancellationToken)
    {
        var request = draft with
        {
            Idempotency = new IdempotencyToken(idempotencyKey, Fingerprint(draft)),
            CorrelationId = correlation.CorrelationId,
        };
        var outcome = await unitOfWork.ExecuteAsync(
            ct => processor.ProcessAsync(request, RefusalMode.Record, enforceLimits: true, ct), cancellationToken);

        // The Failed record is committed by now; the caller still gets the business error, on the first try and on retries.
        if (outcome.Transaction.Status == TransactionStatus.Failed)
        {
            throw new DomainException(outcome.Transaction.FailureCode!, outcome.Transaction.FailureReason!);
        }

        return new TransactionResult(TransactionDto.From(outcome.Transaction, await currentUser.GetAccessScopeAsync(cancellationToken)), outcome.Replayed);
    }

    private static string Fingerprint(TransactionDraft d)
    {
        var text = string.Join('|', d.Type, d.Source?.AccountId, d.Destination?.AccountId, d.Amount.ToString("F2", CultureInfo.InvariantCulture), d.Currency, d.Description?.Trim());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
