using Banking.BuildingBlocks.Application.Modules;
using Banking.BuildingBlocks.Application.Security;
using Banking.Platform.Identity.Authorization;
using Banking.Platform.Identity.Persistence;
using Banking.Platform.Identity.Seeding;
using Banking.Platform.Identity.SignIn;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Platform.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.Platform.Identity;

public static class IdentityRegistration
{
    /// <summary>
    /// JWT bearer authentication with no development bypass. Development validates tokens issued by
    /// <c>dotnet user-jwts</c> (signing key kept in user secrets); every other environment must configure an OIDC
    /// authority and audience or start-up fails.
    /// </summary>
    public static IServiceCollection AddPlatformIdentity(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var authOptions = configuration.GetSection(PlatformAuthenticationOptions.SectionName).Get<PlatformAuthenticationOptions>() ?? new();
        services.Configure<PlatformAuthenticationOptions>(configuration.GetSection(PlatformAuthenticationOptions.SectionName));

        var bearer = configuration.GetSection("Authentication:Schemes:Bearer");
        var localSignIn = configuration.GetSection(LocalSignInOptions.SectionName).Get<LocalSignInOptions>() ?? new LocalSignInOptions();
        var localKey = localSignIn.Enabled ? localSignIn.CreateKey() : null;
        if (localSignIn.Enabled && localKey is null)
        {
            throw new InvalidOperationException(
                "Authentication:LocalSignIn:SigningKey must be set to at least 32 random bytes (base64) from a secret store, " +
                "or set Authentication:LocalSignIn:Enabled to false and use an external identity provider.");
        }

        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing") && string.IsNullOrWhiteSpace(bearer["Authority"]) && localKey is null)
        {
            throw new InvalidOperationException(
                "Outside Development, set Authentication:Schemes:Bearer:Authority to the OIDC identity provider or enable the bank's own sign-in.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep claim names as issued ('sub', 'role'); no legacy WS-* remapping.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "sub";
                options.TokenValidationParameters.RoleClaimType = authOptions.RoleClaimType;
                options.TokenValidationParameters.ValidateLifetime = true;
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromMinutes(1);
                options.RequireHttpsMetadata = !environment.IsDevelopment();
            });

        services.AddSingleton<ISettingDefinitionProvider, SignInSettings>();
        if (localKey is not null)
        {
            var parameters = new LocalTokenParameters(localSignIn.Issuer, localSignIn.Audience, localKey);
            services.AddSingleton(parameters);
            services.AddScoped<LocalSignInService>();

            // Accept the bank's own tokens alongside those of any configured identity provider.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var tvp = options.TokenValidationParameters;
                tvp.ValidIssuers = [.. tvp.ValidIssuers ?? [], .. tvp.ValidIssuer is null ? Array.Empty<string>() : [tvp.ValidIssuer], parameters.Issuer];
                tvp.ValidAudiences = [.. tvp.ValidAudiences ?? [], .. tvp.ValidAudience is null ? Array.Empty<string>() : [tvp.ValidAudience], parameters.Audience];
                tvp.IssuerSigningKeys = [.. tvp.IssuerSigningKeys ?? [], .. tvp.IssuerSigningKey is null ? Array.Empty<Microsoft.IdentityModel.Tokens.SecurityKey>() : [tvp.IssuerSigningKey], parameters.Key];
            });
        }

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddModuleDbContext<IdentityAccessDbContext>(configuration, IdentityAccessDbContext.Schema);
        services.AddSingleton<PermissionEvaluator>();
        services.AddSingleton<IPermissionEvaluator>(sp => sp.GetRequiredService<PermissionEvaluator>());
        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());

        if (environment.IsDevelopment())
        {
            services.AddScoped<IDevelopmentDataSeeder, DevelopmentIdentitySeeder>();
        }

        return services;
    }
}
