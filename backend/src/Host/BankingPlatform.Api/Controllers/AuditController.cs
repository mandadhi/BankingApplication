using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.Platform.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankingPlatform.Api.Controllers;

/// <summary>Who did what, when, and whether the bank's rules allowed it. For auditors; nobody can change it.</summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/audit")]
[Produces("application/json")]
[Tags("Audit")]
public sealed class AuditController(AuditTrailReader reader, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("entries")]
    [ProducesResponseType<PagedResult<AuditEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<AuditEntryDto>> Entries(
        [FromQuery] AuditOutcome? outcome,
        [FromQuery] string? actor,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken,
        [FromQuery, Range(1, 100_000)] int page = 1,
        [FromQuery, Range(1, Paging.MaxPageSize)] int pageSize = Paging.DefaultPageSize)
    {
        Require();
        return reader.ListAsync(new AuditFilter(outcome, actor, from, to), page, pageSize, cancellationToken);
    }

    /// <summary>Counts per outcome.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<AuditSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<AuditSummaryDto> Summary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
    {
        Require();
        return reader.SummarizeAsync(new AuditFilter(null, null, from, to), cancellationToken);
    }

    private void Require()
    {
        if (!currentUser.HasPermission(AuditPermissions.Read))
        {
            throw new ForbiddenAccessException($"Permission '{AuditPermissions.Read}' is required.");
        }
    }
}
