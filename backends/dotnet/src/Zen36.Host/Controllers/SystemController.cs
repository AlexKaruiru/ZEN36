using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Modularity;

namespace Zen36.Host.Controllers;

/// <param name="Screens">The only menu entries this client sees in the module, in order; null = all.</param>
public sealed record ModuleEntitlementDto(string Code, string Name, IReadOnlyList<string>? Screens);

[Route("system")]
public sealed class SystemController(ClientMenu menu) : ApiControllerBase
{
    /// <summary>Licensed modules in this client's menu order. The frontend builds its menu from this; the backend enforces it.</summary>
    [HttpGet("modules")]
    public ActionResult<IReadOnlyList<ModuleEntitlementDto>> ListModules() =>
        Ok(menu.Modules.Select(m => new ModuleEntitlementDto(m.Module.Code, m.Module.Name, m.Screens)).ToList());
}
