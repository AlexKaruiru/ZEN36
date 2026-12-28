using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Services;

namespace Zen36.Modules.Identity.Infrastructure.Mail;

/// <summary>Sends the waiting messages. Safe with several copies of the API: each message is reserved by one.</summary>
internal sealed partial class MailWorker(IServiceScopeFactory scopes, ILogger<MailWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var actor = SystemActor.Begin("system:mail");
                    while (await SendNextAsync(stoppingToken))
                    {
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    LogFailed(e.GetBaseException().Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The API is stopping.
        }
    }

    private async Task<bool> SendNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MailService>().SendNextAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The waiting mail could not be read or saved. {Reason}")]
    private partial void LogFailed(string reason);
}
