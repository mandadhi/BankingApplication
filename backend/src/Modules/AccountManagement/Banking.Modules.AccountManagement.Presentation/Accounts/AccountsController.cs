using Asp.Versioning;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ApplyForAccount;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ChangeAccountStatus;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CloseAccount;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CreateAccount;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ReviewAccount;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountBalance;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountById;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccounts;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountTypes;
using Banking.Modules.AccountManagement.Domain.Accounts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Banking.Modules.AccountManagement.Presentation.Accounts;

/// <summary>
/// Thin HTTP adapter: maps HTTP to MediatR requests and back. Authorization and business rules live in the
/// application pipeline and the domain, not here.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/accounts")]
[Produces("application/json")]
[Tags("Accounts")]
public sealed class AccountsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<AccountSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<AccountSummaryDto>> List(
        [FromQuery] AccountStatus? status,
        [FromQuery] string? branchCode,
        [FromQuery] Guid? customerId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new GetAccountsQuery(status, branchCode, customerId, page, pageSize), cancellationToken);

    [HttpGet("{accountId:guid}", Name = nameof(GetById))]
    [ProducesResponseType<AccountDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AccountDetailsDto> GetById(Guid accountId, CancellationToken cancellationToken) =>
        sender.Send(new GetAccountByIdQuery(accountId), cancellationToken);

    [HttpGet("{accountId:guid}/balance")]
    [ProducesResponseType<AccountBalanceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<AccountBalanceDto> GetBalance(Guid accountId, CancellationToken cancellationToken) =>
        sender.Send(new GetAccountBalanceQuery(accountId), cancellationToken);

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<CreateAccountResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CreateAccountResult>> Create(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateAccountCommand(request.CustomerId, request.AccountTypeCode, request.Currency, request.BranchCode),
            cancellationToken);
        return CreatedAtRoute(nameof(GetById), new { accountId = result.AccountId, version = "1" }, result);
    }

    [HttpGet("types")]
    [ProducesResponseType<IReadOnlyList<AccountTypeDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<AccountTypeDto>> GetTypes(CancellationToken cancellationToken) =>
        sender.Send(new GetAccountTypesQuery(), cancellationToken);

    /// <summary>A customer applies for an account for themselves; it waits for a bank employee's approval.</summary>
    [HttpPost("applications")]
    [Consumes("application/json")]
    [ProducesResponseType<CreateAccountResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CreateAccountResult>> Apply(ApplyForAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApplyForAccountCommand(request.AccountTypeCode, request.Currency, request.BranchCode), cancellationToken);
        return CreatedAtRoute(nameof(GetById), new { accountId = result.AccountId, version = "1" }, result);
    }

    [HttpPost("{accountId:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Approve(Guid accountId, CancellationToken cancellationToken)
    {
        await sender.Send(new ApproveAccountCommand(accountId), cancellationToken);
        return NoContent();
    }

    [HttpPost("{accountId:guid}/reject")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reject(Guid accountId, AccountReasonRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new RejectAccountCommand(accountId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>A customer asks to close their own account. It must be empty; a branch manager decides.</summary>
    [HttpPost("{accountId:guid}/closure")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RequestClosure(Guid accountId, AccountReasonRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new RequestAccountClosureCommand(accountId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>The customer keeps the account after all.</summary>
    [HttpPost("{accountId:guid}/closure/withdraw")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> WithdrawClosure(Guid accountId, CancellationToken cancellationToken)
    {
        await sender.Send(new WithdrawAccountClosureCommand(accountId), cancellationToken);
        return NoContent();
    }

    [HttpPost("{accountId:guid}/closure/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ApproveClosure(Guid accountId, CancellationToken cancellationToken)
    {
        await sender.Send(new ApproveAccountClosureCommand(accountId), cancellationToken);
        return NoContent();
    }

    [HttpPost("{accountId:guid}/closure/decline")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeclineClosure(Guid accountId, AccountReasonRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeclineAccountClosureCommand(accountId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Closure requests waiting for a decision in the caller's branches, oldest first.</summary>
    [HttpGet("closures")]
    [ProducesResponseType<IReadOnlyList<ClosureQueueItemDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<ClosureQueueItemDto>> PendingClosures(CancellationToken cancellationToken) =>
        sender.Send(new GetPendingClosuresQuery(), cancellationToken);

    [HttpPost("{accountId:guid}/freeze")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Freeze(Guid accountId, AccountReasonRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new FreezeAccountCommand(accountId, request.Reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("{accountId:guid}/unfreeze")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Unfreeze(Guid accountId, AccountReasonRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UnfreezeAccountCommand(accountId, request.Reason), cancellationToken);
        return NoContent();
    }
}
