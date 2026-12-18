using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ar/customers")]
public sealed class CustomersController(ICustomerService customers) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CustomerDto>>> List(CancellationToken cancellationToken) =>
        Ok(await customers.ListAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<CustomerDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await customers.GetAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<CustomerDto>> Create(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        var result = await customers.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<CustomerDto>> Update(string code, UpdateCustomerRequest request, CancellationToken cancellationToken) =>
        Respond(await customers.UpdateAsync(code, request, cancellationToken));

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<CustomerDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await customers.ActivateAsync(code, cancellationToken));

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<CustomerDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await customers.DeactivateAsync(code, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
