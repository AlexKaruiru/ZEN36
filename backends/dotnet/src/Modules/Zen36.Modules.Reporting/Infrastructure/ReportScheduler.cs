using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Reporting.Application;

namespace Zen36.Modules.Reporting.Infrastructure;

/// <summary>Polls for due schedules. Safe with several hosts: each slot is claimed by one (see TryClaimAsync).</summary>
internal sealed class ReportScheduler(IServiceScopeFactory scopes, IOptions<ReportingOptions> options, ILogger<ReportScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var every = TimeSpan.FromSeconds(Math.Clamp(options.Value.SchedulerPollSeconds, 10, 3600));
        using var timer = new PeriodicTimer(every);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var actor = SystemActor.Begin("system:report-scheduler");
                await using var scope = scopes.CreateAsyncScope();
                var ran = await scope.ServiceProvider.GetRequiredService<IReportService>().RunDueSchedulesAsync(stoppingToken);
                if (ran > 0)
                {
                    logger.LogInformation("Report scheduler ran {Count} schedule(s)", ran);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Report scheduler tick failed");
            }
        }
    }
}
