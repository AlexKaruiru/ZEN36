using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Services;

namespace Zen36.Modules.Identity.Infrastructure.Notifications;

/// <summary>Changes and mails every few seconds, dates every hour. A step that fails does not stop the others.</summary>
internal sealed partial class NotificationWorker(IServiceScopeFactory scopes, ILogger<NotificationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RemindersEvery = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        var sinceReminders = RemindersEvery;
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                using var actor = SystemActor.Begin("system:notifications");
                await TryAsync(d => d.TellChangesAsync(stoppingToken));
                if ((sinceReminders += Every) >= RemindersEvery && await TryAsync(d => d.TellRemindersAsync(stoppingToken)))
                {
                    sinceReminders = TimeSpan.Zero;
                }

                await TryAsync(d => d.MailAsync(stoppingToken));
            }
        }
        catch (OperationCanceledException)
        {
            // The API is stopping.
        }
    }

    private async Task<bool> TryAsync(Func<NotificationDispatcher, Task> step)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await step(scope.ServiceProvider.GetRequiredService<NotificationDispatcher>());
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            LogFailed(e.GetBaseException().Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Notifications could not be made. {Reason}")]
    private partial void LogFailed(string reason);
}
