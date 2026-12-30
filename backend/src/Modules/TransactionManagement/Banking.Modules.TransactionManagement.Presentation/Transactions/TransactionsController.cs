using Asp.Versioning;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Features.Cash;
using Banking.Modules.TransactionManagement.Application.Features.History;
using Banking.Modules.TransactionManagement.Application.Features.Limits;
using Banking.Modules.TransactionManagement.Application.Features.Reversals;
using Banking.Modules.TransactionManagement.Application.Features.Summary;
using Banking.Modules.TransactionManagement.Application.Features.Transfers;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Banking.Modules.TransactionManagement.Presentation.Transactions;

/// <summary>
/// Deposits, withdrawals and transfers need an <c>Idempotency-Key</c> header. A new transaction returns 201; repeating
/// the same request with the same key returns the original result with 200 and <c>Idempotency-Replayed: true</c>.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/transactions")]
[Produces("application/json")]
[Tags("Transactions")]
public sealed class TransactionsController(ISender sender) : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotency-Replayed";

    [HttpPost("deposit")]
    [Consumes("application/json")]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionDto>> Deposit(
        CashTransactionRequest request, [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey, CancellationToken cancellationToken) =>
        Respond(await sender.Send(new DepositCommand(request.AccountId, request.Amount, request.Currency, request.Description, idempotencyKey), cancellationToken));

    [HttpPost("withdraw")]
    [Consumes("application/json")]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionDto>> Withdraw(
        CashTransactionRequest request, [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey, CancellationToken cancellationToken) =>
        Respond(await sender.Send(new WithdrawCommand(request.AccountId, request.Amount, request.Currency, request.Description, idempotencyKey), cancellationToken));

    /// <summary>Moves money between two of the signed-in customer's own accounts, in the same currency.</summary>
    [HttpPost("transfer")]
    [Consumes("application/json")]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionDto>> Transfer(
        TransferRequest request, [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey, CancellationToken cancellationToken) =>
        Respond(await sender.Send(
            new TransferCommand(request.SourceAccountId, request.DestinationAccountId, request.Amount, request.Currency, request.Description, idempotencyKey), cancellationToken));

    /// <summary>Posts compensating entries for a completed transaction. A transaction can be reversed once.</summary>
    [HttpPost("{transactionId:guid}/reverse")]
    [Consumes("application/json")]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionDto>> Reverse(Guid transactionId, ReverseTransactionRequest request, CancellationToken cancellationToken) =>
        Respond(await sender.Send(new ReverseTransactionCommand(transactionId, request.Reason), cancellationToken));

    /// <summary>Employees must name a customer or an account; customers and auditors may leave both out.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<TransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<TransactionDto>> List(
        [FromQuery] TransactionType? type,
        [FromQuery] TransactionStatus? status,
        [FromQuery] Guid? accountId,
        [FromQuery] string? reference,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken,
        [FromQuery] TransactionSort sort = TransactionSort.Date,
        [FromQuery] bool descending = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize,
        [FromQuery] Guid? customerId = null) =>
        sender.Send(new ListTransactionsQuery(type, status, accountId, reference, from, to, sort, descending, page, pageSize, customerId), cancellationToken);

    [HttpGet("{transactionId:guid}", Name = nameof(GetTransaction))]
    [ProducesResponseType<TransactionDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TransactionDetailsDto> GetTransaction(Guid transactionId, CancellationToken cancellationToken) =>
        sender.Send(new GetTransactionQuery(transactionId), cancellationToken);

    [HttpGet("reference/{reference}")]
    [ProducesResponseType<TransactionDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TransactionDetailsDto> GetByReference(string reference, CancellationToken cancellationToken) =>
        sender.Send(new GetTransactionByReferenceQuery(reference), cancellationToken);

    [HttpGet("accounts/{accountId:guid}")]
    [ProducesResponseType<PagedResult<TransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PagedResult<TransactionDto>> ListForAccount(
        Guid accountId, CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new ListAccountTransactionsQuery(accountId, page, pageSize), cancellationToken);

    /// <summary>Totals per currency and day. Defaults to the last 30 days (UTC).</summary>
    [HttpGet("summary")]
    [ProducesResponseType<TransactionSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<TransactionSummaryDto> Summary(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? accountId, [FromQuery] Guid? customerId, CancellationToken cancellationToken) =>
        sender.Send(new GetTransactionSummaryQuery(from, to, accountId, customerId), cancellationToken);

    /// <summary>Money credited and debited in the calendar month, quarter or year containing a UTC day (default: today).</summary>
    [HttpGet("flow")]
    [ProducesResponseType<MoneyFlowDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<MoneyFlowDto> Flow(
        [FromQuery] DateOnly? on, [FromQuery] Guid? accountId, [FromQuery] Guid? customerId, CancellationToken cancellationToken,
        [FromQuery] FlowPeriod period = FlowPeriod.Month) =>
        sender.Send(new GetMoneyFlowQuery(period, on, accountId, customerId), cancellationToken);

    [HttpGet("limits")]
    [ProducesResponseType<IReadOnlyList<TransactionLimitDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TransactionLimitDto>> Limits(CancellationToken cancellationToken) =>
        sender.Send(new GetTransactionLimitsQuery(), cancellationToken);

    [HttpPut("limits/{type}/{currency}")]
    [Consumes("application/json")]
    [ProducesResponseType<TransactionLimitDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TransactionLimitDto> ChangeLimit(TransactionType type, string currency, ChangeLimitRequest request, CancellationToken cancellationToken) =>
        sender.Send(new ChangeTransactionLimitCommand(type, currency, request.PerTransaction, request.Daily), cancellationToken);

    private ActionResult<TransactionDto> Respond(TransactionResult result)
    {
        if (!result.Replayed)
        {
            return CreatedAtRoute(nameof(GetTransaction), new { transactionId = result.Transaction.TransactionId, version = "1" }, result.Transaction);
        }

        Response.Headers[ReplayedHeader] = "true";
        return Ok(result.Transaction);
    }
}

/// <remarks>
/// Currency: Must match the account's currency; guards against posting to the wrong account.
/// </remarks>
public sealed record CashTransactionRequest(Guid AccountId, decimal Amount, string Currency, string? Description);

public sealed record TransferRequest(Guid SourceAccountId, Guid DestinationAccountId, decimal Amount, string Currency, string? Description);

public sealed record ReverseTransactionRequest(string Reason);

public sealed record ChangeLimitRequest(decimal PerTransaction, decimal Daily);
