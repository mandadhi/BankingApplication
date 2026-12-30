using Asp.Versioning;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Features.Customers;
using Banking.Modules.CustomerManagement.Application.Features.Notifications;
using Banking.Modules.CustomerManagement.Application.Features.Documents;
using Banking.Modules.CustomerManagement.Application.Features.Relationships;
using Banking.Modules.CustomerManagement.Domain.Customers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Banking.Modules.CustomerManagement.Presentation.Customers;

/// <summary>Customer profiles: self-service for customers, directory for staff.</summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/customers")]
[Produces("application/json")]
[Tags("Customers")]
public sealed class CustomersController(ISender sender) : ControllerBase
{
    /// <summary>Room for the other form fields and the multipart boundaries.</summary>
    private const int FormOverheadBytes = 64 * 1024;

    [HttpGet("me")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CustomerProfileDto> GetMine(CancellationToken cancellationToken) => sender.Send(new GetMyProfileQuery(), cancellationToken);

    [HttpPut("me")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerProfileDto> UpdateMine(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new UpdateMyProfileCommand(
                request.FirstName, request.LastName, request.Email, request.Phone, request.DateOfBirth, request.AddressLine,
                request.City, request.PostalCode, request.Country, request.NationalId, request.Occupation),
            cancellationToken);

    /// <summary>What the bank decided about the caller's accounts, transfers and applications: the latest 30.</summary>
    [HttpGet("me/notifications")]
    [ProducesResponseType<CustomerNotificationsDto>(StatusCodes.Status200OK)]
    public Task<CustomerNotificationsDto> GetMyNotifications(CancellationToken cancellationToken) =>
        sender.Send(new GetMyNotificationsQuery(), cancellationToken);

    [HttpPost("me/notifications/read")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> MarkNotificationsRead(MarkNotificationsReadRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new MarkNotificationsReadCommand(request.Ids), cancellationToken);
        return NoContent();
    }

    /// <summary>Registers a person at a branch. They become an active customer when their application is approved.</summary>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CustomerProfileDto>> Register(RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = await sender.Send(
            new RegisterCustomerCommand(
                request.BranchCode, request.FirstName, request.LastName, request.Email, request.Phone, request.DateOfBirth, request.AddressLine,
                request.City, request.PostalCode, request.Country, request.NationalId, request.Occupation),
            cancellationToken);
        return CreatedAtRoute(nameof(GetCustomer), new { customerId = customer.CustomerId, version = "1" }, customer);
    }

    /// <summary>Staff directory. <c>search</c> matches part of the name, email, phone or customer number, or a whole customer id.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CustomerSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<CustomerSummaryDto>> List(
        [FromQuery] string? search,
        [FromQuery] CustomerStatus? status,
        [FromQuery] KycStatus? kycStatus,
        [FromQuery] DateOnly? kycExpiresBy,
        [FromQuery] DateOnly? registeredFrom,
        [FromQuery] DateOnly? registeredTo,
        CancellationToken cancellationToken,
        [FromQuery] CustomerSort sort = CustomerSort.Name,
        [FromQuery] bool descending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new ListCustomersQuery(search, page, pageSize, status, kycStatus, kycExpiresBy, registeredFrom, registeredTo, sort, descending), cancellationToken);

    [HttpGet("{customerId:guid}", Name = nameof(GetCustomer))]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CustomerProfileDto> GetCustomer(Guid customerId, CancellationToken cancellationToken) =>
        sender.Send(new GetCustomerByIdQuery(customerId), cancellationToken);

    /// <summary>Changing the name, date of birth or identity number of a verified customer resets their KYC status.</summary>
    [HttpPut("{customerId:guid}")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerProfileDto> Update(Guid customerId, UpdateProfileRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new UpdateCustomerCommand(
                customerId, request.FirstName, request.LastName, request.Email, request.Phone, request.DateOfBirth, request.AddressLine,
                request.City, request.PostalCode, request.Country, request.NationalId, request.Occupation),
            cancellationToken);

    [HttpPut("{customerId:guid}/mailing-address")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CustomerProfileDto> SetMailingAddress(Guid customerId, PostalAddress request, CancellationToken cancellationToken) =>
        sender.Send(new SetMailingAddressCommand(customerId, request), cancellationToken);

    /// <summary>Mail goes to the residential address again.</summary>
    [HttpDelete("{customerId:guid}/mailing-address")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CustomerProfileDto> RemoveMailingAddress(Guid customerId, CancellationToken cancellationToken) =>
        sender.Send(new SetMailingAddressCommand(customerId, null), cancellationToken);

    /// <summary>Suspends (<c>Suspended</c>), reinstates (<c>Active</c>) or closes (<c>Closed</c>) a customer.</summary>
    [HttpPost("{customerId:guid}/status")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerProfileDto> ChangeStatus(Guid customerId, ChangeCustomerStatusRequest request, CancellationToken cancellationToken) =>
        sender.Send(new ChangeCustomerStatusCommand(customerId, request.Status, request.Reason), cancellationToken);

    [HttpGet("{customerId:guid}/accounts")]
    [ProducesResponseType<IReadOnlyList<CustomerAccountDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<CustomerAccountDto>> Accounts(Guid customerId, CancellationToken cancellationToken) =>
        sender.Send(new GetCustomerAccountsQuery(customerId), cancellationToken);

    /// <summary>The latest entries across the customer's own accounts. For filters and paging use <c>GET transactions?customerId=</c>.</summary>
    [HttpGet("{customerId:guid}/transactions")]
    [ProducesResponseType<IReadOnlyList<CustomerTransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<CustomerTransactionDto>> Transactions(Guid customerId, CancellationToken cancellationToken, [FromQuery] int take = 10) =>
        sender.Send(new GetCustomerTransactionsQuery(customerId, take), cancellationToken);

    [HttpGet("{customerId:guid}/relationships")]
    [ProducesResponseType<IReadOnlyList<CustomerRelationshipDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<CustomerRelationshipDto>> Relationships(Guid customerId, CancellationToken cancellationToken) =>
        sender.Send(new ListRelationshipsQuery(customerId), cancellationToken);

    /// <summary>Makes the customer a joint holder of an account that belongs to someone else.</summary>
    [HttpPost("{customerId:guid}/relationships")]
    [Consumes("application/json")]
    [ProducesResponseType<IReadOnlyList<CustomerRelationshipDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<IReadOnlyList<CustomerRelationshipDto>> AddJointHolder(Guid customerId, AddJointHolderRequest request, CancellationToken cancellationToken) =>
        sender.Send(new AddJointHolderCommand(customerId, request.AccountId), cancellationToken);

    [HttpGet("{customerId:guid}/kyc")]
    [ProducesResponseType<CustomerKycDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CustomerKycDto> Kyc(Guid customerId, CancellationToken cancellationToken) => sender.Send(new GetCustomerKycQuery(customerId), cancellationToken);

    [HttpGet("{customerId:guid}/documents")]
    [ProducesResponseType<IReadOnlyList<CustomerDocumentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<CustomerDocumentDto>> Documents(Guid customerId, CancellationToken cancellationToken) =>
        sender.Send(new ListDocumentsQuery(customerId), cancellationToken);

    /// <summary>PDF, JPEG or PNG, at most 5 MB. Identity documents need a number and an expiry date.</summary>
    [HttpPost("{customerId:guid}/documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(CustomerDocument.MaxFileBytes + FormOverheadBytes)]
    [ProducesResponseType<CustomerDocumentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CustomerDocumentDto>> UploadDocument(Guid customerId, [FromForm] UploadDocumentRequest request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await request.File.CopyToAsync(buffer, cancellationToken);
        var document = await sender.Send(
            new UploadDocumentCommand(customerId, request.Type, request.DocumentNumber, request.ExpiresOn, request.File.FileName, buffer.ToArray()), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, document);
    }

    [HttpGet("{customerId:guid}/audit-history")]
    [ProducesResponseType<PagedResult<CustomerAuditDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PagedResult<CustomerAuditDto>> AuditHistory(
        Guid customerId, CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new GetCustomerAuditHistoryQuery(customerId, page, pageSize), cancellationToken);
}

public sealed record RegisterCustomerRequest(
    string BranchCode,
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    DateOnly DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode,
    string Country,
    string NationalId,
    string Occupation);

public sealed record ChangeCustomerStatusRequest(CustomerStatus Status, string Reason);

public sealed record MarkNotificationsReadRequest(IReadOnlyCollection<Guid> Ids);

public sealed record AddJointHolderRequest(Guid AccountId);

/// <summary>Form fields of an upload.</summary>
public sealed class UploadDocumentRequest
{
    public DocumentType Type { get; set; }

    public string? DocumentNumber { get; set; }

    public DateOnly? ExpiresOn { get; set; }

    public required IFormFile File { get; set; }
}

public sealed record UpdateProfileRequest(
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    DateOnly DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode,
    string Country,
    string? NationalId,
    string Occupation);
