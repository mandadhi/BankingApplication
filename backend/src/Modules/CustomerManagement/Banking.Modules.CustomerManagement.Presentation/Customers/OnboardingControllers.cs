using Asp.Versioning;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Features.Applications;
using Banking.Modules.CustomerManagement.Application.Features.Documents;
using Banking.Modules.CustomerManagement.Application.Features.Relationships;
using Banking.Modules.CustomerManagement.Domain.Customers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Banking.Modules.CustomerManagement.Presentation.Customers;

/// <summary>Onboarding: applying to become a customer, and the bank's review.</summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/customer-applications")]
[Produces("application/json")]
[Tags("Customer applications")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class CustomerApplicationsController(ISender sender) : ControllerBase
{
    /// <summary>Customers leave <c>customerId</c> out; employees must name the customer.</summary>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CustomerApplicationDto>> Submit(SubmitApplicationRequest request, CancellationToken cancellationToken)
    {
        var application = await sender.Send(new SubmitApplicationCommand(request.CustomerId, request.BranchCode), cancellationToken);
        return CreatedAtRoute(nameof(GetApplication), new { applicationId = application.ApplicationId, version = "1" }, application);
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<CustomerApplicationDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<CustomerApplicationDto>> List(
        [FromQuery] ApplicationStatus? status,
        [FromQuery] Guid? customerId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new ListApplicationsQuery(status, customerId, page, pageSize), cancellationToken);

    [HttpGet("{applicationId:guid}", Name = nameof(GetApplication))]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CustomerApplicationDto> GetApplication(Guid applicationId, CancellationToken cancellationToken) =>
        sender.Send(new GetApplicationQuery(applicationId), cancellationToken);

    [HttpPost("{applicationId:guid}/start-review")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerApplicationDto> StartReview(Guid applicationId, CancellationToken cancellationToken) =>
        sender.Send(new StartApplicationReviewCommand(applicationId), cancellationToken);

    [HttpPost("{applicationId:guid}/request-information")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerApplicationDto> RequestInformation(Guid applicationId, RequestInformationRequest request, CancellationToken cancellationToken) =>
        sender.Send(new RequestApplicationInformationCommand(applicationId, request.Note), cancellationToken);

    [HttpPost("{applicationId:guid}/resubmit")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerApplicationDto> Resubmit(Guid applicationId, ResubmitApplicationRequest request, CancellationToken cancellationToken) =>
        sender.Send(new ResubmitApplicationCommand(applicationId, request.Note), cancellationToken);

    /// <summary>Needs verified KYC. The customer becomes active.</summary>
    [HttpPost("{applicationId:guid}/approve")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerApplicationDto> Approve(Guid applicationId, CancellationToken cancellationToken) =>
        sender.Send(new ApproveApplicationCommand(applicationId), cancellationToken);

    [HttpPost("{applicationId:guid}/reject")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerApplicationDto> Reject(Guid applicationId, RejectionRequest request, CancellationToken cancellationToken) =>
        sender.Send(new RejectApplicationCommand(applicationId, request.Reason), cancellationToken);

    [HttpPost("{applicationId:guid}/withdraw")]
    [ProducesResponseType<CustomerApplicationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerApplicationDto> Withdraw(Guid applicationId, CancellationToken cancellationToken) =>
        sender.Send(new WithdrawApplicationCommand(applicationId), cancellationToken);
}

/// <summary>Uploaded identity and address documents.</summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/customer-documents")]
[Produces("application/json")]
[Tags("Customer documents")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class CustomerDocumentsController(ISender sender) : ControllerBase
{
    /// <summary>The file, always as a download. Every opening by an employee is recorded.</summary>
    [HttpGet("{documentId:guid}/content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Content(Guid documentId, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new OpenDocumentCommand(documentId), cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>The customer's KYC is verified once a valid identity and a valid address document are both verified.</summary>
    [HttpPost("{documentId:guid}/verify")]
    [ProducesResponseType<CustomerDocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerDocumentDto> Verify(Guid documentId, CancellationToken cancellationToken) => sender.Send(new VerifyDocumentCommand(documentId), cancellationToken);

    [HttpPost("{documentId:guid}/reject")]
    [Consumes("application/json")]
    [ProducesResponseType<CustomerDocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CustomerDocumentDto> Reject(Guid documentId, RejectionRequest request, CancellationToken cancellationToken) =>
        sender.Send(new RejectDocumentCommand(documentId, request.Reason), cancellationToken);
}

/// <summary>Joint account holders. They are added under the customer: <c>POST customers/{customerId}/relationships</c>.</summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/customer-relationships")]
[Produces("application/json")]
[Tags("Customers")]
public sealed class CustomerRelationshipsController(ISender sender) : ControllerBase
{
    [HttpPost("{relationshipId:guid}/end")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> End(Guid relationshipId, RejectionRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new EndRelationshipCommand(relationshipId, request.Reason), cancellationToken);
        return NoContent();
    }
}

public sealed record SubmitApplicationRequest(Guid? CustomerId, string BranchCode);

public sealed record RequestInformationRequest(string Note);

public sealed record ResubmitApplicationRequest(string? Note);

public sealed record RejectionRequest(string Reason);
