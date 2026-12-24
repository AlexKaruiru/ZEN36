namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// Runs a block of work as a named system user (first-admin setup, scheduled jobs), so audited saves have a "who"
/// without a signed-in person. Flows with async calls; ends when the returned scope is disposed.
/// </summary>
public static class SystemActor
{
    private static readonly AsyncLocal<(string? Name, IReadOnlyCollection<string>? OrgUnits)> Actor = new();

    public static string? Current => Actor.Value.Name;

    /// <summary>Units the work is limited to; null = every unit.</summary>
    public static IReadOnlyCollection<string>? OrgUnits => Actor.Value.OrgUnits;

    /// <param name="name">Shown as CreatedBy/ModifiedBy, e.g. "system:bootstrap".</param>
    /// <param name="orgUnits">Work done for one user: only the units that user may see.</param>
    public static IDisposable Begin(string name, IReadOnlyCollection<string>? orgUnits = null)
    {
        var previous = Actor.Value;
        Actor.Value = (name, orgUnits);
        return new Scope(previous);
    }

    private sealed class Scope((string? Name, IReadOnlyCollection<string>? OrgUnits) previous) : IDisposable
    {
        public void Dispose() => Actor.Value = previous;
    }
}
