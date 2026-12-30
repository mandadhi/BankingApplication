using Banking.Modules.FundTransfer.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Banking.Modules.FundTransfer.Infrastructure.Clearing;

/// <summary>
/// Polls the clearing network for settled interbank transfers. Single-instance design, like the outbox processor:
/// several API instances would need row claiming or a leader lease.
/// </summary>
internal sealed partial class InterbankClearingWorker(IServiceScopeFactory scopeFactory, TimeProvider time, ILogger<InterbankClearingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var settled = await scope.ServiceProvider.GetRequiredService<IInterbankClearingProcessor>().SettleDueAsync(stoppingToken);
                if (settled > 0)
                {
                    LogSettled(logger, settled);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Clearing network settled {Count} interbank transfers")]
    private static partial void LogSettled(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Interbank clearing run failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
