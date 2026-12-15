namespace Zen36.SharedKernel;

/// <summary>Time source. Inject this instead of calling DateTime.Now, so tests can control time.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }

    DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);
}
