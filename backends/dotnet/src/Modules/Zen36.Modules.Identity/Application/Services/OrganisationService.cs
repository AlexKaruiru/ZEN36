using Microsoft.Extensions.Options;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Services;

public sealed record OrgUnitDto(Guid Id, string Code, string Name, OrgUnitKind Kind, string? ParentCode, bool IsActive, string CreatedBy, DateTimeOffset CreatedAt);

public sealed record CreateOrgUnitRequest(string Code, string Name, OrgUnitKind Kind, string? ParentCode);

public sealed record RenameOrgUnitRequest(string Name);

public sealed record SetOrgUnitActiveRequest(bool IsActive);

/// <summary>What documents print about the client. Name = the company in the organisation; null when there is none yet.</summary>
public sealed record CompanyDto(string? Name, string? Address, string? Phone, string? Email, string? Website, string? TaxPin, string? Logo, string? PaymentDetails = null, string? Colour = null);

/// <summary>What anyone may see before signing in.</summary>
public sealed record BrandDto(string? Name, string? Logo, string? Colour);

/// <summary>Replaces everything; leave out what is not to be printed. Logo: a PNG or JPEG as a data URL.</summary>
public sealed record SetCompanyRequest(string? Address, string? Phone, string? Email, string? Website, string? TaxPin, string? Logo, string? PaymentDetails = null, string? Colour = null);

public sealed record SetUserScopeRequest(IReadOnlyList<string>? UnitCodes);

/// <summary>Assigned: the units given to the user. Effective: those plus everything under them; null = every unit.</summary>
public sealed record UserScopeDto(Guid UserId, string UserName, IReadOnlyList<string> Assigned, IReadOnlyList<string>? Effective);

/// <summary>Company, branches and departments, plus which of them each user may see (branch scope).</summary>
public sealed class OrganisationService(
    IIdentityRepository store,
    IIdentityUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IOptionsMonitor<IamOptions> options) : IOrganisation
{
    public async Task<IReadOnlyList<OrgUnitDto>> ListAsync(CancellationToken cancellationToken)
    {
        var units = await store.ListOrgUnitsAsync(cancellationToken);
        var codes = units.ToDictionary(u => u.Id, u => u.Code);
        return [.. units.Select(u => ToDto(u, codes))];
    }

    public async Task<Result<OrgUnitDto>> CreateAsync(CreateOrgUnitRequest request, CancellationToken cancellationToken)
    {
        if (request.Kind == OrgUnitKind.Branch && !options.CurrentValue.Branches)
        {
            return OrganisationErrors.BranchesOff;
        }

        var units = await store.ListOrgUnitsAsync(cancellationToken);
        if (request.Kind == OrgUnitKind.Company && units.Any(u => u.Kind == OrgUnitKind.Company))
        {
            return OrganisationErrors.OneCompany;
        }

        OrgUnit? parent = null;
        if (!string.IsNullOrWhiteSpace(request.ParentCode) && (parent = units.FirstOrDefault(u => u.Code == request.ParentCode.Trim().ToUpperInvariant())) is null)
        {
            return OrganisationErrors.NotFound(request.ParentCode);
        }

        var created = OrgUnit.Create(request.Code, request.Name, request.Kind, parent);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (units.Any(u => u.Code == created.Value.Code))
        {
            return OrganisationErrors.Exists(created.Value.Code);
        }

        store.Add(created.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return OrganisationErrors.Exists(created.Value.Code);
        }

        return ToDto(created.Value, units.Append(created.Value).ToDictionary(u => u.Id, u => u.Code));
    }

    public Task<Result<OrgUnitDto>> RenameAsync(Guid id, RenameOrgUnitRequest request, CancellationToken cancellationToken) =>
        WithUnitAsync(id, (unit, _) => unit.Rename(request.Name), cancellationToken);

    public Task<Result<OrgUnitDto>> SetActiveAsync(Guid id, bool active, CancellationToken cancellationToken) =>
        WithUnitAsync(id, (unit, all) =>
        {
            if (!active && all.Any(u => u.ParentId == unit.Id && u.IsActive))
            {
                return OrganisationErrors.HasActiveChildren;
            }

            if (active && all.FirstOrDefault(u => u.Id == unit.ParentId) is { IsActive: false } parent)
            {
                return OrganisationErrors.Invalid($"Parent '{parent.Code}' is switched off.");
            }

            unit.SetActive(active);
            return Result.Success();
        }, cancellationToken);

    public async Task<CompanyDto> GetCompanyAsync(CancellationToken cancellationToken) =>
        ToDto((await CompanyAsync(cancellationToken))?.Name, await store.GetCompanyDetailsAsync(cancellationToken));

    public async Task<BrandDto> GetBrandAsync(CancellationToken cancellationToken)
    {
        var company = await GetCompanyAsync(cancellationToken);
        return new BrandDto(company.Name, company.Logo, company.Colour);
    }

    public Task<Result<CompanyDto>> SetCompanyAsync(SetCompanyRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<CompanyDto>(async ct =>
        {
            if (await CompanyAsync(ct) is not { } company)
            {
                return OrganisationErrors.NoCompany;
            }

            await unitOfWork.LockAsync<OrgUnit>([company.Id], ct);
            var found = await store.GetCompanyDetailsAsync(ct);
            var details = found ?? new CompanyDetails(company.Id);
            var changed = details.Change(request.Address, request.Phone, request.Email, request.Website, request.TaxPin, request.Logo, request.PaymentDetails, request.Colour);
            if (changed.IsFailure)
            {
                return changed.Error;
            }

            if (found is null)
            {
                store.Add(details);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return ToDto(company.Name, details);
        }, cancellationToken);

    private async Task<OrgUnit?> CompanyAsync(CancellationToken cancellationToken) =>
        (await store.ListOrgUnitsAsync(cancellationToken)).FirstOrDefault(u => u.Kind == OrgUnitKind.Company);

    private static CompanyDto ToDto(string? name, CompanyDetails? d) => new(name, d?.Address, d?.Phone, d?.Email, d?.Website, d?.TaxPin, d?.Logo, d?.PaymentDetails, d?.Colour);

    public async Task<Result<UserScopeDto>> GetUserScopeAsync(Guid userId, CancellationToken cancellationToken) =>
        await store.GetUserAsync(userId, false, cancellationToken) is { } user ? await ScopeDtoAsync(user, cancellationToken) : IdentityErrors.UserNotFound(userId);

    /// <summary>Replaces the user's units (empty = every unit). Widening someone's view is sensitive: never on yourself.</summary>
    public Task<Result<UserScopeDto>> SetUserScopeAsync(Guid userId, SetUserScopeRequest request, string? ip, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<UserScopeDto>(async ct =>
        {
            if (!options.CurrentValue.Branches)
            {
                return OrganisationErrors.BranchesOff;
            }

            await unitOfWork.LockAsync<AppUser>([userId], ct);
            if (await store.GetUserAsync(userId, false, ct) is not { } user)
            {
                return IdentityErrors.UserNotFound(userId);
            }

            if (string.Equals(user.UserName, currentUser.UserName, StringComparison.OrdinalIgnoreCase))
            {
                return IdentityErrors.CannotApproveSelf;
            }

            var wanted = (request.UnitCodes ?? []).Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length > 0).Distinct().ToList();
            var units = await store.ListOrgUnitsAsync(ct);
            var unknown = wanted.Where(c => !units.Any(u => u.Code == c && u.IsActive)).ToList();
            if (unknown.Count > 0)
            {
                return OrganisationErrors.UnknownUnits(unknown);
            }

            foreach (var row in await store.GetScopeRowsAsync(userId, ct))
            {
                store.Remove(row);
            }

            foreach (var unit in units.Where(u => wanted.Contains(u.Code)))
            {
                store.Add(new UserOrgScope(userId, unit.Id));
            }

            store.Add(new SecurityEvent(SecurityEventKind.ScopeChanged, user.Id, user.UserName, currentUser.UserName, ip,
                wanted.Count == 0 ? "All units" : string.Join(", ", wanted), clock.UtcNow));
            await unitOfWork.SaveChangesAsync(ct);
            return await ScopeDtoAsync(user, ct);
        }, cancellationToken);

    /// <summary>Codes the user may see, sub-units included; null = every unit. Goes into the access token.</summary>
    public async Task<IReadOnlyList<string>?> EffectiveScopeAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.Branches)
        {
            return null;
        }

        var assigned = (await store.GetScopeRowsAsync(userId, cancellationToken)).Select(r => r.OrgUnitId).ToHashSet();
        return assigned.Count == 0 ? null : Expand(await store.ListOrgUnitsAsync(cancellationToken), assigned);
    }

    async Task<OrgUnitInfo?> IOrganisation.FindAsync(string code, CancellationToken cancellationToken)
    {
        var units = await store.ListOrgUnitsAsync(cancellationToken);
        var codes = units.ToDictionary(u => u.Id, u => u.Code);
        return units.FirstOrDefault(u => u.Code == code.Trim().ToUpperInvariant()) is { } unit ? ToInfo(unit, codes) : null;
    }

    async Task<IReadOnlyList<OrgUnitInfo>> IOrganisation.ListAsync(CancellationToken cancellationToken)
    {
        var units = await store.ListOrgUnitsAsync(cancellationToken);
        var codes = units.ToDictionary(u => u.Id, u => u.Code);
        return [.. units.Select(u => ToInfo(u, codes))];
    }

    async Task<IReadOnlyList<string>> IOrganisation.WithDescendantsAsync(string code, CancellationToken cancellationToken)
    {
        var units = await store.ListOrgUnitsAsync(cancellationToken);
        return units.FirstOrDefault(u => u.Code == code.Trim().ToUpperInvariant()) is { } unit ? Expand(units, [unit.Id]) : [];
    }

    internal static List<string> Expand(IReadOnlyList<OrgUnit> units, HashSet<Guid> roots)
    {
        var seen = new HashSet<Guid>(roots);
        var queue = new Queue<Guid>(roots);
        while (queue.TryDequeue(out var id))
        {
            foreach (var child in units.Where(u => u.ParentId == id && seen.Add(u.Id)))
            {
                queue.Enqueue(child.Id);
            }
        }

        return [.. units.Where(u => seen.Contains(u.Id)).Select(u => u.Code).Order(StringComparer.Ordinal)];
    }

    private async Task<UserScopeDto> ScopeDtoAsync(AppUser user, CancellationToken cancellationToken)
    {
        var rows = (await store.GetScopeRowsAsync(user.Id, cancellationToken)).Select(r => r.OrgUnitId).ToHashSet();
        var units = await store.ListOrgUnitsAsync(cancellationToken);
        return new UserScopeDto(user.Id, user.UserName, [.. units.Where(u => rows.Contains(u.Id)).Select(u => u.Code).Order(StringComparer.Ordinal)],
            rows.Count == 0 ? null : Expand(units, rows));
    }

    private Task<Result<OrgUnitDto>> WithUnitAsync(Guid id, Func<OrgUnit, IReadOnlyList<OrgUnit>, Result> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<OrgUnitDto>(async ct =>
        {
            await unitOfWork.LockAsync<OrgUnit>([id], ct);
            var units = await store.ListOrgUnitsAsync(ct);
            if (await store.GetOrgUnitAsync(id, ct) is not { } unit)
            {
                return OrganisationErrors.NotFound(id.ToString());
            }

            var done = action(unit, units);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return ToDto(unit, units.ToDictionary(u => u.Id, u => u.Code));
        }, cancellationToken);

    private static OrgUnitDto ToDto(OrgUnit u, IReadOnlyDictionary<Guid, string> codes) =>
        new(u.Id, u.Code, u.Name, u.Kind, u.ParentId is { } p ? codes.GetValueOrDefault(p) : null, u.IsActive, u.CreatedBy, u.CreatedAt);

    private static OrgUnitInfo ToInfo(OrgUnit u, IReadOnlyDictionary<Guid, string> codes) =>
        new(u.Code, u.Name, u.Kind.ToString(), u.ParentId is { } p ? codes.GetValueOrDefault(p) : null, u.IsActive);
}
