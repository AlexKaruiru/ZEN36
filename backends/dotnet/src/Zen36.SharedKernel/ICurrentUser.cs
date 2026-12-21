namespace Zen36.SharedKernel;

/// <summary>
/// Who is making the request. Injected (scoped), never a static. <see cref="UserName"/> is null when
/// nobody is signed in; saving an audited entity then fails, so nothing is ever stamped "Guest".
/// </summary>
public interface ICurrentUser
{
    string? UserName { get; }

    bool HasPermission(string permission);

    /// <summary>True when one of the user's roles puts them under supervision in <paramref name="module"/>: their records then always wait for a checker.</summary>
    bool IsSupervisedIn(string module) => false;

    /// <summary>Organisation unit codes the user may see (sub-units included); null = every unit.</summary>
    IReadOnlyCollection<string>? OrgUnits => null;

    bool CanSeeOrgUnit(string? code) => code is null || OrgUnits is not { } units || units.Contains(code, StringComparer.OrdinalIgnoreCase);
}
