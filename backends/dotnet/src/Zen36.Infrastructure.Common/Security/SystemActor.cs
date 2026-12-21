namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// Runs a block of work as a named system user (first-admin setup, scheduled jobs), so audited saves have a "who"
/// without a signed-in person. Flows with async calls; ends when the returned scope is disposed.
/// </summary>
public static class SystemActor
{
    private static readonly AsyncLocal<string?> Actor = new();

    public static string? Current => Actor.Value;

    /// <param name="name">Shown as CreatedBy/ModifiedBy, e.g. "system:bootstrap".</param>
    public static IDisposable Begin(string name)
    {
        var previous = Actor.Value;
        Actor.Value = name;
        return new Scope(previous);
    }

    private sealed class Scope(string? previous) : IDisposable
    {
        public void Dispose() => Actor.Value = previous;
    }
}
