namespace Banking.Platform.Identity;

/// <summary>
/// Bound from <c>Authentication</c>. Token validation parameters themselves are bound by ASP.NET Core from
/// <c>Authentication:Schemes:Bearer</c> (Authority, ValidAudiences, ValidIssuer, signing keys).
/// </summary>
public sealed class PlatformAuthenticationOptions
{
    public const string SectionName = "Authentication";

    /// <summary>Claim carrying platform roles. <c>role</c> for dotnet user-jwts; <c>roles</c> for Entra ID app roles.</summary>
    public string RoleClaimType { get; set; } = "role";
}
