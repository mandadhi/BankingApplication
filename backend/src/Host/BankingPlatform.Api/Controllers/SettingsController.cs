using Asp.Versioning;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Platform.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankingPlatform.Api.Controllers;

/// <summary>Runtime switches and limits the bank administrator controls. Every change is audited.</summary>
[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/settings")]
[Produces("application/json")]
[Tags("Settings")]
public sealed class SettingsController(BankSettingsAdministration administration, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SettingGroupDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<SettingGroupDto>> List(CancellationToken cancellationToken)
    {
        Require(SettingsPermissions.Read);
        return administration.ListAsync(cancellationToken);
    }

    [HttpPut("{key}")]
    [Consumes("application/json")]
    [ProducesResponseType<SettingDto>(StatusCodes.Status200OK)]
    public Task<SettingDto> Update(string key, UpdateSettingRequest request, CancellationToken cancellationToken)
    {
        Require(SettingsPermissions.Manage);
        return administration.UpdateAsync(key, request.Value, cancellationToken);
    }

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission))
        {
            throw new ForbiddenAccessException($"Permission '{permission}' is required.");
        }
    }
}

public sealed record UpdateSettingRequest(string? Value);
