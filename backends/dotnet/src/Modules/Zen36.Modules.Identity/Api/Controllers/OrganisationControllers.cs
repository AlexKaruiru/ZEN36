using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Services;

namespace Zen36.Modules.Identity.Api.Controllers;

/// <summary>Company, branches and departments. Codes never change; switch a unit off instead of deleting it.</summary>
[Route("iam/org-units")]
public sealed class OrgUnitsController(OrganisationService organisation) : IdentityControllerBase
{
    [RequirePermission("core.org.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrgUnitDto>>> List(CancellationToken cancellationToken) => Ok(await organisation.ListAsync(cancellationToken));

    [RequirePermission("core.org.manage")]
    [HttpPost]
    public async Task<ActionResult<OrgUnitDto>> Create(CreateOrgUnitRequest request, CancellationToken cancellationToken) =>
        Created(await organisation.CreateAsync(request, cancellationToken));

    [RequirePermission("core.org.manage")]
    [HttpPost("{id:guid}/rename")]
    public async Task<ActionResult<OrgUnitDto>> Rename(Guid id, RenameOrgUnitRequest request, CancellationToken cancellationToken) =>
        Respond(await organisation.RenameAsync(id, request, cancellationToken));

    [RequirePermission("core.org.manage")]
    [HttpPost("{id:guid}/active")]
    public async Task<ActionResult<OrgUnitDto>> SetActive(Guid id, SetOrgUnitActiveRequest request, CancellationToken cancellationToken) =>
        Respond(await organisation.SetActiveAsync(id, request.IsActive, cancellationToken));
}

/// <summary>Read by the web server for the sign-in page, the menu and the browser tab.</summary>
[Route("iam/brand")]
public sealed class BrandController(OrganisationService organisation) : IdentityControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<BrandDto>> Get(CancellationToken cancellationToken) => Ok(await organisation.GetBrandAsync(cancellationToken));
}

/// <summary>Address, tax PIN and logo for the documents. Everyone who signs in may read it: they print papers.</summary>
[Route("iam/company")]
public sealed class CompanyController(OrganisationService organisation) : IdentityControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CompanyDto>> Get(CancellationToken cancellationToken) => Ok(await organisation.GetCompanyAsync(cancellationToken));

    [RequirePermission("core.org.manage")]
    [HttpPut]
    public async Task<ActionResult<CompanyDto>> Set(SetCompanyRequest request, CancellationToken cancellationToken) =>
        Respond(await organisation.SetCompanyAsync(request, cancellationToken));
}

/// <summary>Which units a user may see (branch scope). No units = every unit. Takes effect at the next sign-in or refresh.</summary>
[Route("iam/users/{id:guid}/scope")]
public sealed class UserScopeController(OrganisationService organisation) : IdentityControllerBase
{
    [RequirePermission("core.users.view")]
    [HttpGet]
    public async Task<ActionResult<UserScopeDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await organisation.GetUserScopeAsync(id, cancellationToken));

    [RequirePermission("core.users.approve")]
    [HttpPost]
    public async Task<ActionResult<UserScopeDto>> Set(Guid id, SetUserScopeRequest request, CancellationToken cancellationToken) =>
        Respond(await organisation.SetUserScopeAsync(id, request, Ip, cancellationToken));
}
