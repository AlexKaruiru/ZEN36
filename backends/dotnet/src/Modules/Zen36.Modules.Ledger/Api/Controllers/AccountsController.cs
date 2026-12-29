using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/accounts")]
public sealed class AccountsController(IAccountService accounts) : ApiControllerBase
{
    [RequirePermission("fin.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountDto>>> List(CancellationToken cancellationToken) =>
        Ok(await accounts.ListAsync(cancellationToken));

    [RequirePermission("fin.accounts.edit")]

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await accounts.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fin.accounts.edit")]
    [HttpPost("import")]
    public async Task<ActionResult<ImportResult>> Import(ImportRequest<CreateAccountRequest> request, CancellationToken cancellationToken) =>
        OkOrProblem(await accounts.ImportAsync(request, cancellationToken));
}
