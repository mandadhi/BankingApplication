using Asp.Versioning;
using Banking.Platform.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankingPlatform.Api.Controllers;

/// <summary>
/// The caller's own identity, roles, permissions and data scope as the server sees them. The UI uses it for
/// navigation; it never uses it as a source of truth for authorization (the API re-checks every request).
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/me")]
[Tags("Identity")]
public sealed class MeController(CurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    public async Task<CurrentUserResponse> Get(CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return new CurrentUserResponse(
            currentUser.SubjectId!,
            currentUser.Roles.Order(StringComparer.Ordinal).ToArray(),
            currentUser.GetPermissions().Order(StringComparer.Ordinal).ToArray(),
            new AccessScopeResponse(scope.IsGlobal, scope.CustomerId, scope.BranchCodes.Order(StringComparer.Ordinal).ToArray()));
    }
}

public sealed record CurrentUserResponse(string SubjectId, string[] Roles, string[] Permissions, AccessScopeResponse Scope);

public sealed record AccessScopeResponse(bool IsGlobal, Guid? CustomerId, string[] BranchCodes);
