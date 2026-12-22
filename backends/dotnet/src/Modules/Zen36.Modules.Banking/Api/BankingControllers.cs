using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Banking.Application;
using Zen36.Modules.Banking.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Banking.Api;

public abstract class BnkControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

/// <summary>Maps between the ERP and core banking: branches, job roles and GL accounts.</summary>
[Route("bnk/maps")]
public sealed class BankingMapsController(BankingSetupService setup) : BnkControllerBase
{
    [HttpGet("branches")]
    [RequirePermission("bnk.access.view")]
    public async Task<ActionResult<IReadOnlyList<BranchMapDto>>> Branches(CancellationToken ct) => Ok(await setup.BranchMapsAsync(ct));

    [HttpPut("branches")]
    [RequirePermission("bnk.setup.manage")]
    public async Task<ActionResult<BranchMapDto>> SetBranch(BranchMapRequest request, CancellationToken ct) => Respond(await setup.SetBranchMapAsync(request, ct));

    [HttpGet("roles")]
    [RequirePermission("bnk.access.view")]
    public async Task<ActionResult<IReadOnlyList<RoleMapDto>>> Roles(CancellationToken ct) => Ok(await setup.RoleMapsAsync(ct));

    /// <summary>The core banking roles of a job title (in a department, or anywhere).</summary>
    [HttpPut("roles")]
    [RequirePermission("bnk.setup.manage")]
    public async Task<ActionResult<RoleMapDto>> SetRoles(RoleMapRequest request, CancellationToken ct) => Respond(await setup.SetRoleMapAsync(request, ct));

    [HttpDelete("roles/{id:guid}")]
    [RequirePermission("bnk.setup.manage")]
    public async Task<ActionResult> RemoveRoles(Guid id, CancellationToken ct) => await setup.RemoveRoleMapAsync(id, ct) is { IsFailure: true } r ? ToProblem(r.Error) : NoContent();

    [HttpGet("gl")]
    [RequirePermission("bnk.gl.import")]
    public async Task<ActionResult<IReadOnlyList<GlMapDto>>> Gl(CancellationToken ct) => Ok(await setup.GlMapsAsync(ct));

    [HttpPut("gl")]
    [RequirePermission("bnk.setup.manage")]
    public async Task<ActionResult<GlMapDto>> SetGl(GlMapRequest request, CancellationToken ct) => Respond(await setup.SetGlMapAsync(request, ct));
}

/// <summary>Staff access to core banking: users, HR sync, requests, maker-checker approval and sending.</summary>
[Route("bnk/access")]
public sealed class AccessController(AccessService access) : BnkControllerBase
{
    [HttpGet("users")]
    [RequirePermission("bnk.access.view")]
    public async Task<ActionResult<IReadOnlyList<CoreUserDto>>> Users([FromQuery] CoreUserStatus? status, CancellationToken ct) => Ok(await access.CoreUsersAsync(status, ct));

    /// <summary>First load of a user that already exists in core banking.</summary>
    [HttpPost("users")]
    [RequirePermission("bnk.setup.manage")]
    public async Task<ActionResult<CoreUserDto>> Register(RegisterCoreUserRequest request, CancellationToken ct) => Created(await access.RegisterAsync(request, ct));

    /// <summary>Raises create, enable, change and disable requests from HR joiners, movers and leavers.</summary>
    [HttpPost("sync")]
    [RequirePermission("bnk.access.request")]
    public async Task<ActionResult<AccessSyncDto>> Sync([FromQuery] DateOnly? asOf, CancellationToken ct) => Ok(await access.SyncAsync(asOf, ct));

    [HttpGet("requests")]
    [RequirePermission("bnk.access.view")]
    public async Task<ActionResult<IReadOnlyList<AccessRequestDto>>> Requests([FromQuery] AccessStatus? status, [FromQuery] string? staff, CancellationToken ct) =>
        Ok(await access.RequestsAsync(status, staff, ct));

    [HttpPost("requests")]
    [RequirePermission("bnk.access.request")]
    public async Task<ActionResult<AccessRequestDto>> Raise(RaiseAccessRequest request, CancellationToken ct) => Created(await access.RaiseAsync(request, ct));

    [HttpPost("requests/{number}/approve")]
    [RequirePermission("bnk.access.approve")]
    public async Task<ActionResult<AccessRequestDto>> Approve(string number, CancellationToken ct) => Respond(await access.ApproveAsync(number, ct));

    [HttpPost("requests/{number}/reject")]
    [RequirePermission("bnk.access.approve")]
    public async Task<ActionResult<AccessRequestDto>> Reject(string number, RejectAccessRequest request, CancellationToken ct) => Respond(await access.RejectAsync(number, request, ct));

    /// <summary>Sends approved (and retryable failed) requests to core banking; disables first.</summary>
    [HttpPost("process")]
    [RequirePermission("bnk.access.approve")]
    public async Task<ActionResult<AccessProcessDto>> Process(CancellationToken ct) => Respond(await access.ProcessAsync(ct));
}

/// <summary>Core banking daily GL totals posted to the ledger.</summary>
[Route("bnk/gl")]
public sealed class CoreGlController(CoreGlService gl) : BnkControllerBase
{
    [HttpGet]
    [RequirePermission("bnk.gl.import")]
    public async Task<ActionResult<IReadOnlyList<GlBatchDto>>> List([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => Ok(await gl.ListAsync(from, to, ct));

    [HttpPost]
    [RequirePermission("bnk.gl.import")]
    public async Task<ActionResult<GlBatchDto>> Import(ImportGlRequest request, CancellationToken ct) => Created(await gl.ImportAsync(request, ct));

    [HttpGet("{date}")]
    [RequirePermission("bnk.gl.import")]
    public async Task<ActionResult<GlBatchDto>> Get(DateOnly date, CancellationToken ct) => Respond(await gl.GetAsync(date, ct));

    [HttpPost("{date}/post")]
    [RequirePermission("bnk.gl.post")]
    public async Task<ActionResult<GlBatchDto>> Post(DateOnly date, CancellationToken ct) => Respond(await gl.PostAsync(date, ct));
}
