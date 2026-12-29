using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Services;

/// <summary>
/// Lays the approved settings over the settings file: before the first request, after a change, and every minute for changes
/// made through another copy of the API. While the database cannot be read the last known settings stay.
/// </summary>
public sealed partial class SettingsLoader(IServiceScopeFactory scopes, ModuleRegistry registry, SettingOverrides overrides, IConfiguration configuration, ILogger<SettingsLoader> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _one = new(1, 1);

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await _one.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var changes = await scope.ServiceProvider.GetRequiredService<ISettingStore>().AppliedAsync(cancellationToken);
            var known = registry.Enabled.SelectMany(m => m.Settings).Select(s => s.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            overrides.Replace(changes.Where(c => c.NewValue is not null && known.Contains(c.Key)).ToDictionary(c => c.Key, c => c.NewValue!));
            BusinessTime.Use(configuration["Company:TimeZone"]);
        }
        finally
        {
            _one.Release();
        }
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await TryLoadAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    public override void Dispose()
    {
        _one.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await TryLoadAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // The API is stopping.
        }
    }

    private async Task TryLoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            await LoadAsync(cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            LogNotLoaded(e.GetBaseException().Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The changed settings could not be read; those from before (at start: the settings file) apply. {Reason}")]
    private partial void LogNotLoaded(string reason);
}
