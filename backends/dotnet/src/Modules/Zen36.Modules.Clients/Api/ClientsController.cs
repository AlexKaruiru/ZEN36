using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Clients.Application;
using Zen36.SharedKernel;

namespace Zen36.Modules.Clients.Api;

/// <summary>Our clients: what each has, every version of it, and the settings file for its installation.</summary>
[Route("clients")]
[RequirePermission(ClientService.View, ClientService.Manage)]
public sealed class ClientsController(ClientService clients) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClientSummaryDto>>> List(CancellationToken ct) => Ok(await clients.ListAsync(ct));

    [HttpGet("options")]
    public ActionResult<ClientOptionsDto> Options() => Ok(clients.Options());

    [HttpPost]
    [RequirePermission(ClientService.Manage)]
    public async Task<ActionResult<ClientDto>> Create(CreateClientRequest request, CancellationToken ct) => Respond(await clients.CreateAsync(request, ct), StatusCodes.Status201Created);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClientDto>> Get(Guid id, CancellationToken ct) => Respond(await clients.GetAsync(id, ct));

    [HttpPut("{id:guid}")]
    [RequirePermission(ClientService.Manage)]
    public async Task<ActionResult<ClientDto>> Change(Guid id, ChangeClientRequest request, CancellationToken ct) => Respond(await clients.ChangeAsync(id, request, ct));

    [HttpGet("{id:guid}/settings")]
    public async Task<ActionResult<ClientSettingsDto>> Settings(Guid id, CancellationToken ct) => Respond(await clients.SettingsAsync(id, ct));

    private ActionResult<T> Respond<T>(Result<T> result, int status = StatusCodes.Status200OK) => result.IsSuccess ? StatusCode(status, result.Value) : ToProblem(result.Error);
}
