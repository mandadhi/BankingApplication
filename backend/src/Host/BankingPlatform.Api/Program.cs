using Banking.Platform.Observability;
using BankingPlatform.Api.Extensions;
using Serilog;

// Plain (non-reloadable) bootstrap logger for start-up failures; the host replaces it with the configured logger.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);
    builder.Host.UseDefaultServiceProvider(o =>
    {
        // Catch captive dependencies and missing registrations at start-up in every environment.
        o.ValidateScopes = true;
        o.ValidateOnBuild = true;
    });

    builder.Services.AddPlatformObservability(builder.Configuration, "banking-platform-api");
    builder.Services.AddBankingPlatform(builder.Configuration, builder.Environment);

    var app = builder.Build();
    await app.InitializeDatabaseAsync();
    app.UseBankingPlatform();
    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Banking Platform API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Entry point; public partial so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
