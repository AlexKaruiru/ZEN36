using Microsoft.Extensions.Configuration;

namespace Zen36.Infrastructure.Common.Modularity;

public static class ConfigurationLists
{
    /// <summary>
    /// A list setting taken whole from the strongest source that has it (client file over appsettings.json, environment
    /// over both). .NET's own binding merges lists by position, so a client file saying ["hr"] would keep every other
    /// entry of the default list. An empty list ([]) counts as set. Null when no source has it.
    /// </summary>
    public static IReadOnlyList<string>? ReadWholeList(this IConfiguration configuration, string path)
    {
        if (configuration is not IConfigurationRoot root)
        {
            throw new ArgumentException("Give the whole configuration, not a section.", nameof(configuration));
        }

        foreach (var provider in root.Providers.Reverse())
        {
            var keys = provider.GetChildKeys([], path).Distinct(StringComparer.OrdinalIgnoreCase).Order(ConfigurationKeyComparer.Instance).ToList();
            if (keys.Count > 0)
            {
                return [.. keys.Select(k => provider.TryGet(ConfigurationPath.Combine(path, k), out var value) ? value?.Trim() : null).OfType<string>().Where(v => v.Length > 0)];
            }

            if (provider.TryGet(path, out _))
            {
                return [];
            }
        }

        return null;
    }
}
