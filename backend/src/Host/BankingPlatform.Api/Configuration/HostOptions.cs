namespace BankingPlatform.Api.Configuration;

/// <summary>Bound from <c>RateLimiting</c>. Limits are per authenticated subject (or client IP when anonymous).</summary>
internal sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public int ReadPermitsPerMinute { get; set; } = 300;

    public int WritePermitsPerMinute { get; set; } = 60;
}

/// <summary>Bound from <c>Cors</c>. Empty by default: production serves the UI from the same origin.</summary>
internal sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "ui";

    public string[] AllowedOrigins { get; set; } = [];
}
