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

    public static readonly Error NoCompany = Error.Rule("iam.no_company", "Add the company to the organisation first.");

    public static Error CompanyInvalid(string message) => Error.Validation("iam.company_invalid", message);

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

/// <summary>What the client's papers print besides the company's name. One row, with the id of the company's <see cref="OrgUnit"/>.</summary>
public sealed class CompanyDetails : AuditableEntity
{
    /// <summary>A data URL. The screen shrinks the picture first, so this is far more than a sharp logo needs.</summary>
    public const int MaxLogo = 200_000;

    private CompanyDetails()
    {
    }

    public CompanyDetails(Guid companyId) => Id = companyId;

    public string? Address { get; private set; }

    public string? Phone { get; private set; }

    public string? Email { get; private set; }

    public string? Website { get; private set; }

    public string? TaxPin { get; private set; }

    /// <summary>Bank account or paybill, printed on invoices and statements.</summary>
    public string? PaymentDetails { get; private set; }

    public string? Logo { get; private set; }

    /// <summary>Of the screens, for everyone who has not picked their own: a ready-made colour (green) or #rrggbb.</summary>
    public string? Colour { get; private set; }

    /// <summary>Replaces everything; empty = not printed.</summary>
    public Result Change(string? address, string? phone, string? email, string? website, string? taxPin, string? logo, string? paymentDetails = null, string? colour = null)
    {
        var pin = Clean(taxPin)?.ToUpperInvariant();
        var (a, p, e, w, pay, l) = (Clean(address), Clean(phone), Clean(email), Clean(website), Clean(paymentDetails), Clean(logo));
        if (a?.Length > 300 || p?.Length > 50 || e?.Length > 100 || w?.Length > 100 || pay?.Length > 500)
        {
            return OrganisationErrors.CompanyInvalid("Address up to 300 characters, phone 50, e-mail and website 100, how to pay 500.");
        }

        if (e is not null && (e.Contains(' ') || e.IndexOf('@') is <= 0 || e.EndsWith('@')))
        {
            return OrganisationErrors.CompanyInvalid("The e-mail address is not complete.");
        }

        if (pin is not null && (pin.Length is < 5 or > 20 || !pin.All(char.IsAsciiLetterOrDigit)))
        {
            return OrganisationErrors.CompanyInvalid("The tax PIN has 5 to 20 letters and digits, such as P051234567A.");
        }

        if (l is not null && !IsPicture(l))
        {
            return OrganisationErrors.CompanyInvalid("The logo must be a PNG or JPEG picture of at most 150 KB.");
        }

        var c = Clean(colour)?.ToLowerInvariant();
        if (c is not null && !IsColour(c))
        {
            return OrganisationErrors.CompanyInvalid("The colour is the name of a ready-made one, or # and six digits or letters a to f.");
        }

        (Address, Phone, Email, Website, TaxPin, PaymentDetails, Logo, Colour) = (a, p, e, w, pin, pay, l, c);
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The names are the frontend's (skins.ts): one it does not know shows the usual colour.</summary>
    private static bool IsColour(string colour) =>
        colour[0] == '#' ? colour.Length == 7 && colour.Skip(1).All(char.IsAsciiHexDigitLower) : colour.Length <= 20 && colour.All(char.IsAsciiLetterLower);

    /// <summary>The first bytes must be those of a PNG or JPEG: a file named so may be something else.</summary>
    private static bool IsPicture(string logo)
    {
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47], jpeg = [0xFF, 0xD8, 0xFF];
        const string pngUrl = "data:image/png;base64,", jpegUrl = "data:image/jpeg;base64,";
        var isPng = logo.StartsWith(pngUrl, StringComparison.Ordinal);
        if (logo.Length > MaxLogo || (!isPng && !logo.StartsWith(jpegUrl, StringComparison.Ordinal)))
        {
            return false;
        }

        var bytes = new byte[logo.Length];
        return Convert.TryFromBase64String(logo[(isPng ? pngUrl : jpegUrl).Length..], bytes, out var length)
            && bytes.AsSpan(0, length).StartsWith(isPng ? png : jpeg);
    }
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
