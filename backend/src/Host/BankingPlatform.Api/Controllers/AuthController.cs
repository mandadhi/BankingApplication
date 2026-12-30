using Asp.Versioning;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Platform.Identity.SignIn;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SignInResult = Banking.Platform.Identity.SignIn.SignInResult;

namespace BankingPlatform.Api.Controllers;

/// <summary>The bank's own email/password sign-in and customer self sign-up. Anonymous by design.</summary>
[ApiController]
[ApiVersion(1.0)]
[AllowAnonymous]
[Route("api/v{version:apiVersion}/auth")]
[Produces("application/json")]
[Tags("Identity")]
public sealed class AuthController(IServiceProvider services, IBankSettings settings, IConfiguration configuration, IHostEnvironment environment) : ControllerBase
{
    [HttpGet("options")]
    [ProducesResponseType<SignInOptionsResponse>(StatusCodes.Status200OK)]
    public async Task<SignInOptionsResponse> Options(CancellationToken cancellationToken)
    {
        var enabled = services.GetService<LocalSignInService>() is not null;
        var demo = environment.IsDevelopment() && enabled
            ? (configuration.GetSection("Identity:DevelopmentProfiles").Get<List<DemoProfile>>() ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.Email) && !string.IsNullOrWhiteSpace(p.Role))
                .Select(p => new DemoAccountResponse(p.Email!, $"{p.FirstName} {p.LastName}".Trim(), p.Role!, p.BranchCodes.FirstOrDefault()))
                .ToArray()
            : [];
        return new SignInOptionsResponse(
            enabled,
            enabled && await settings.GetBooleanAsync(SignInSettings.SelfSignupEnabled, cancellationToken),
            LocalSignInService.PasswordMinLength,
            demo,
            demo.Length > 0 ? configuration["Identity:DevelopmentPassword"] : null);
    }

    [HttpPost("signin")]
    [Consumes("application/json")]
    [ProducesResponseType<SessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SignIn(SignInRequest request, CancellationToken cancellationToken) =>
        ToResponse(await Service().SignInAsync(request.Email, request.Password, cancellationToken));

    [HttpPost("signup")]
    [Consumes("application/json")]
    [ProducesResponseType<SessionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SignUp(SignUpRequest request, CancellationToken cancellationToken) =>
        ToResponse(await Service().SignUpAsync(request, cancellationToken));

    private LocalSignInService Service() =>
        services.GetService<LocalSignInService>() ?? throw new Banking.BuildingBlocks.Application.Exceptions.NotFoundException("Sign-in with a password is not enabled on this server.");

    private IActionResult ToResponse(SignInResult result)
    {
        if (result.Session is not null)
        {
            Response.Headers.CacheControl = "no-store";
            return StatusCode(result.Status, result.Session);
        }

        // Same problem shape (type, traceId) as every other API error.
        var factory = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.ProblemDetailsFactory>();
        ProblemDetails problem;
        if (result.Errors is not null)
        {
            var modelState = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
            foreach (var (field, messages) in result.Errors)
            {
                foreach (var message in messages)
                {
                    modelState.AddModelError(field, message);
                }
            }

            problem = factory.CreateValidationProblemDetails(HttpContext, modelState, result.Status, "Validation failed", detail: result.Message);
        }
        else
        {
            var title = result.Status switch { 401 => "Sign-in failed", 423 => "Locked", 409 => "Conflict", _ => "Not allowed" };
            problem = factory.CreateProblemDetails(HttpContext, result.Status, title, detail: result.Message);
        }

        problem.Extensions["code"] = result.Code;
        return new ObjectResult(problem) { StatusCode = result.Status, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>Mutable for configuration binding.</summary>
    internal sealed class DemoProfile
    {
        public string? Email { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string? Role { get; set; }

        public List<string> BranchCodes { get; set; } = [];
    }
}

public sealed record SignInRequest(string? Email, string? Password);

public sealed record DemoAccountResponse(string Email, string DisplayName, string Role, string? BranchCode);

public sealed record SignInOptionsResponse(bool PasswordSignInEnabled, bool SelfSignupEnabled, int PasswordMinLength, DemoAccountResponse[] DemoAccounts, string? DemoPassword);
