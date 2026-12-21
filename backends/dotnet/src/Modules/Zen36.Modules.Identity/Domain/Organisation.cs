using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Domain;

public static class OrganisationErrors
{
    public static Error Invalid(string message) => Error.Validation("iam.org_unit_invalid", message);

    public static Error NotFound(string code) => Error.NotFound("iam.org_unit_not_found", $"Organisation unit '{code}' not found.");

    public static Error Exists(string code) => Error.Conflict("iam.org_unit_exists", $"Organisation unit '{code}' already exists.");

    public static readonly Error HasActiveChildren = Error.Rule("iam.org_unit_has_children", "Switch off the units under it first.");

    public static readonly Error OneCompany = Error.Rule("iam.one_company", "There is already a company; add branches and departments under it.");

    public static readonly Error BranchesOff = Error.Rule("iam.branches_off", "Branches are switched off for this client (Iam:Branches).");

    public static Error UnknownUnits(IEnumerable<string> codes) =>
        Error.Validation("iam.org_units_unknown", $"Unknown or switched-off units: {string.Join(", ", codes)}.");
}

public enum OrgUnitKind
{
    Company,
    Branch,
    Department,
}

/// <summary>
/// One company, branches under it, departments under the company, a branch or another department. The code never
/// changes (records in other modules keep it); switch a unit off instead of deleting it.
/// </summary>
public sealed class OrgUnit : AuditableEntity
{
    private OrgUnit()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public OrgUnitKind Kind { get; private set; }

    public Guid? ParentId { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<OrgUnit> Create(string code, string name, OrgUnitKind kind, OrgUnit? parent)
    {
        if (!IdentityErrors.Code(code, 2, 20, "_-") || !IdentityErrors.Required(name, 100))
        {
            return OrganisationErrors.Invalid("Code 2 to 20 characters (letters, digits, _ -); name 1 to 100.");
        }

        var fits = kind switch
        {
            OrgUnitKind.Company => parent is null,
            OrgUnitKind.Branch => parent is { Kind: OrgUnitKind.Company },
            _ => parent is not null,
        };
        if (!fits)
        {
            return OrganisationErrors.Invalid("A company has no parent; a branch sits under the company; a department under the company, a branch or a department.");
        }

        if (parent is { IsActive: false })
        {
            return OrganisationErrors.Invalid($"Parent '{parent.Code}' is switched off.");
        }

        return new OrgUnit { Code = code.Trim().ToUpperInvariant(), Name = name.Trim(), Kind = kind, ParentId = parent?.Id, IsActive = true };
    }

    public Result Rename(string name)
    {
        if (!IdentityErrors.Required(name, 100))
        {
            return OrganisationErrors.Invalid("Name 1 to 100 characters.");
        }

        Name = name.Trim();
        return Result.Success();
    }

    public void SetActive(bool active) => IsActive = active;
}

/// <summary>A unit a user may see. A user with no rows sees every unit; a unit includes everything under it.</summary>
public sealed class UserOrgScope : Entity
{
    private UserOrgScope()
    {
    }

    public UserOrgScope(Guid userId, Guid orgUnitId)
    {
        UserId = userId;
        OrgUnitId = orgUnitId;
    }

    public Guid UserId { get; private set; }

    public Guid OrgUnitId { get; private set; }
}
