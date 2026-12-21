namespace Zen36.Modules.Identity.Contracts;

/// <summary>Organisation units for other modules (check a branch code, show a name). Kind: Company, Branch or Department.</summary>
public sealed record OrgUnitInfo(string Code, string Name, string Kind, string? ParentCode, bool IsActive);

public interface IOrganisation
{
    Task<OrgUnitInfo?> FindAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrgUnitInfo>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The unit and every unit under it (codes), e.g. to filter records of a branch and its departments.</summary>
    Task<IReadOnlyList<string>> WithDescendantsAsync(string code, CancellationToken cancellationToken);
}
