using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ar/customers")]
public sealed class CustomersController(ICustomerService customers) : ApiControllerBase
{
    [RequirePermission("fin.ar.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CustomerDto>>> List(CancellationToken cancellationToken) =>
        Ok(await customers.ListAsync(cancellationToken));

    [RequirePermission("fin.ar.view")]

    [HttpGet("{code}")]
    public async Task<ActionResult<CustomerDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await customers.GetAsync(code, cancellationToken));

    [RequirePermission("fin.ar.edit")]

    [HttpPost]
    public async Task<ActionResult<CustomerDto>> Create(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        var result = await customers.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fin.ar.edit")]
    [HttpPost("import")]
    public async Task<ActionResult<ImportResult>> Import(ImportRequest<CreateCustomerRequest> request, CancellationToken cancellationToken) =>
        OkOrProblem(await customers.ImportAsync(request, cancellationToken));

    [RequirePermission("fin.ar.edit")]

    [HttpPut("{code}")]
    public async Task<ActionResult<CustomerDto>> Update(string code, UpdateCustomerRequest request, CancellationToken cancellationToken) =>
        Respond(await customers.UpdateAsync(code, request, cancellationToken));

    [RequirePermission("fin.ar.edit")]

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<CustomerDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await customers.ActivateAsync(code, cancellationToken));

    [RequirePermission("fin.ar.edit")]

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<CustomerDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await customers.DeactivateAsync(code, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
