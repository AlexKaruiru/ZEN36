using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ap/suppliers")]
public sealed class SuppliersController(ISupplierService suppliers) : ApiControllerBase
{
    [RequirePermission("fin.ap.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupplierDto>>> List(CancellationToken cancellationToken) =>
        Ok(await suppliers.ListAsync(cancellationToken));

    [RequirePermission("fin.ap.view")]

    [HttpGet("{code}")]
    public async Task<ActionResult<SupplierDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await suppliers.GetAsync(code, cancellationToken));

    [RequirePermission("fin.ap.edit")]

    [HttpPost]
    public async Task<ActionResult<SupplierDto>> Create(CreateSupplierRequest request, CancellationToken cancellationToken)
    {
        var result = await suppliers.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fin.ap.edit")]
    [HttpPost("import")]
    public async Task<ActionResult<ImportResult>> Import(ImportRequest<CreateSupplierRequest> request, CancellationToken cancellationToken) =>
        OkOrProblem(await suppliers.ImportAsync(request, cancellationToken));

    [RequirePermission("fin.ap.edit")]

    [HttpPut("{code}")]
    public async Task<ActionResult<SupplierDto>> Update(string code, UpdateSupplierRequest request, CancellationToken cancellationToken) =>
        Respond(await suppliers.UpdateAsync(code, request, cancellationToken));

    [RequirePermission("fin.ap.edit")]

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<SupplierDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await suppliers.ActivateAsync(code, cancellationToken));

    [RequirePermission("fin.ap.edit")]

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<SupplierDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await suppliers.DeactivateAsync(code, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
