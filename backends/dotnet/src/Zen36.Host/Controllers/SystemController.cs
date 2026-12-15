using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Modularity;

namespace Zen36.Host.Controllers;

public sealed record ModuleEntitlementDto(string Code, string Name);

[Route("api/v1/system")]
public sealed class SystemController(ModuleRegistry modules) : ApiControllerBase
{
    /// <summary>Licensed modules. The frontend builds its menu from this; the backend enforces it.</summary>
    [HttpGet("modules")]
    public ActionResult<IReadOnlyList<ModuleEntitlementDto>> ListModules() =>
        Ok(modules.Enabled.Select(m => new ModuleEntitlementDto(m.Code, m.Name)).ToList());
}
