using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>
/// Settings changed on the settings screen, laid over the files and the environment. Replacing them reloads every options
/// class, so a change applies without a restart.
/// </summary>
public sealed class SettingOverrides : ConfigurationProvider, IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    /// <summary>All of them at once; a key that is no longer there goes back to the file's value.</summary>
    public void Replace(IReadOnlyDictionary<string, string> values)
    {
        if (values.Count == Data.Count && values.All(v => Data.TryGetValue(v.Key, out var old) && old == v.Value))
        {
            return;
        }

        Data = values.ToDictionary(v => v.Key, string? (v) => v.Value, StringComparer.OrdinalIgnoreCase);
        OnReload();
    }

    /// <summary>What the files and the environment say, without the overrides.</summary>
    public string? FileValue(IConfiguration configuration, string key)
    {
        foreach (var provider in ((IConfigurationRoot)configuration).Providers.Reverse().Where(p => p != this))
        {
            if (provider.TryGet(key, out var value))
            {
                return value;
            }
        }

        return null;
    }
}

public static class LiveOptions
{
    /// <summary>
    /// Binds a section so that classes taking IOptions&lt;T&gt; also see changed settings: .NET's own IOptions is read once
    /// per process. Each scope (request) gets the values as they are when it starts.
    /// </summary>
    public static IServiceCollection ConfigureLive<T>(this IServiceCollection services, IConfiguration section)
        where T : class
    {
        services.Configure<T>(section);
        return services.AddTransient<IOptions<T>>(sp => Options.Create(sp.GetRequiredService<IOptionsMonitor<T>>().CurrentValue));
    }
}
