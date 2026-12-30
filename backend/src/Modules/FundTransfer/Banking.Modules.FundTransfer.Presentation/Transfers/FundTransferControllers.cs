using Asp.Versioning;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Features.Banks;
using Banking.Modules.FundTransfer.Application.Features.Fx;
using Banking.Modules.FundTransfer.Application.Features.Cash;
using Banking.Modules.FundTransfer.Application.Features.Ledger;
using Banking.Modules.FundTransfer.Application.Features.Transfers;
using Banking.Modules.FundTransfer.Domain.Transfers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Banking.Modules.FundTransfer.Presentation.Transfers;

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/transfers")]
[Produces("application/json")]
[Tags("Transfers")]
public sealed class TransfersController(ISender sender) : ControllerBase
{
    [HttpGet("banks")]
    [ProducesResponseType<IReadOnlyList<PartnerBankDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PartnerBankDto>> Banks(CancellationToken cancellationToken) => sender.Send(new GetPartnerBanksQuery(), cancellationToken);

    [HttpGet("banks/manage")]
    [ProducesResponseType<IReadOnlyList<PartnerBankAdminDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PartnerBankAdminDto>> ManageBanks(CancellationToken cancellationToken) =>
        sender.Send(new ListPartnerBanksForAdminQuery(), cancellationToken);

    [HttpPut("banks/{code}")]
    [Consumes("application/json")]
    [ProducesResponseType<PartnerBankAdminDto>(StatusCodes.Status200OK)]
    public Task<PartnerBankAdminDto> SaveBank(string code, SavePartnerBankRequest request, CancellationToken cancellationToken) =>
        sender.Send(new SavePartnerBankCommand(code, request.Name, request.IsEnabled), cancellationToken);

    [HttpPost("beneficiaries/lookup")]
    [Consumes("application/json")]
    [ProducesResponseType<BeneficiaryLookupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<BeneficiaryLookupDto> Lookup(BeneficiaryLookupRequest request, CancellationToken cancellationToken) =>
        sender.Send(new LookupBeneficiaryQuery(request.AccountNumber), cancellationToken);

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<TransferDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransferDto>> Create(CreateTransferRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateTransferCommand(
                request.SourceAccountId, request.Type, request.Amount, request.Remarks, request.DestinationAccountNumber,
                request.BeneficiaryName, request.BeneficiaryAccountNumber, request.BankCode, request.DestinationCurrency),
            cancellationToken);
        return CreatedAtRoute(nameof(GetTransfer), new { transferId = result.TransferId, version = "1" }, result);
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<TransferDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<TransferDto>> List(
        [FromQuery] TransferStatus? status,
        [FromQuery] TransferType? type,
        [FromQuery] Guid? accountId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new ListTransfersQuery(status, type, accountId, page, pageSize), cancellationToken);

    [HttpGet("{transferId:guid}", Name = nameof(GetTransfer))]
    [ProducesResponseType<TransferDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TransferDto> GetTransfer(Guid transferId, CancellationToken cancellationToken) =>
        sender.Send(new GetTransferQuery(transferId), cancellationToken);

    [HttpPost("{transferId:guid}/approve")]
    [ProducesResponseType<TransferDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TransferDto> Approve(Guid transferId, CancellationToken cancellationToken) =>
        sender.Send(new ApproveTransferCommand(transferId), cancellationToken);

    [HttpPost("{transferId:guid}/reject")]
    [Consumes("application/json")]
    [ProducesResponseType<TransferDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TransferDto> Reject(Guid transferId, ReasonRequest request, CancellationToken cancellationToken) =>
        sender.Send(new RejectTransferCommand(transferId, request.Reason), cancellationToken);
}

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/ledger")]
[Produces("application/json")]
[Tags("Ledger")]
public sealed class LedgerController(ISender sender) : ControllerBase
{
    [HttpGet("accounts/{accountId:guid}/entries")]
    [ProducesResponseType<PagedResult<LedgerEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PagedResult<LedgerEntryDto>> Entries(
        Guid accountId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new GetLedgerEntriesQuery(accountId, page, pageSize), cancellationToken);
}

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/cash")]
[Produces("application/json")]
[Tags("Cash desk")]
public sealed class CashController(ISender sender) : ControllerBase
{
    [HttpPost("deposits")]
    [Consumes("application/json")]
    [ProducesResponseType<LedgerEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<LedgerEntryDto> Deposit(CashRequest request, CancellationToken cancellationToken) =>
        sender.Send(new PostCashDepositCommand(request.AccountId, request.Amount, request.Narrative), cancellationToken);

    [HttpPost("withdrawals")]
    [Consumes("application/json")]
    [ProducesResponseType<LedgerEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<LedgerEntryDto> Withdraw(CashRequest request, CancellationToken cancellationToken) =>
        sender.Send(new PostCashWithdrawalCommand(request.AccountId, request.Amount, request.Narrative), cancellationToken);
}

public sealed record CreateTransferRequest(
    Guid SourceAccountId,
    TransferType Type,
    decimal Amount,
    string? Remarks,
    string? DestinationAccountNumber,
    string? BeneficiaryName,
    string? BeneficiaryAccountNumber,
    string? BankCode,
    string? DestinationCurrency = null);

public sealed record BeneficiaryLookupRequest(string AccountNumber);

public sealed record ReasonRequest(string Reason);

public sealed record CashRequest(Guid AccountId, decimal Amount, string? Narrative);

public sealed record SavePartnerBankRequest(string Name, bool IsEnabled);

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/fx")]
[Produces("application/json")]
[Tags("Foreign exchange")]
public sealed class FxController(ISender sender) : ControllerBase
{
    [HttpGet("rates")]
    [ProducesResponseType<FxRatesDto>(StatusCodes.Status200OK)]
    public Task<FxRatesDto> Rates(CancellationToken cancellationToken) => sender.Send(new GetFxRatesQuery(), cancellationToken);

    [HttpPut("rates/{currency}")]
    [Consumes("application/json")]
    [ProducesResponseType<FxRateDto>(StatusCodes.Status200OK)]
    public Task<FxRateDto> SetRate(string currency, SetFxRateRequest request, CancellationToken cancellationToken) =>
        sender.Send(new SetFxRateCommand(currency, request.UnitsPerBase), cancellationToken);

    [HttpGet("quote")]
    [ProducesResponseType<FxQuoteDto>(StatusCodes.Status200OK)]
    public Task<FxQuoteDto> Quote([FromQuery] string from, [FromQuery] string to, [FromQuery] decimal amount, CancellationToken cancellationToken) =>
        sender.Send(new GetFxQuoteQuery(from, to, amount), cancellationToken);
}

public sealed record SetFxRateRequest(decimal UnitsPerBase);
