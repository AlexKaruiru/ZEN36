using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/posting-rules")]
public sealed class PostingRulesController(IPostingRuleService rules) : ApiControllerBase
{
    [RequirePermission("fin.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PostingRuleDto>>> List(CancellationToken cancellationToken) =>
        Ok(await rules.ListAsync(cancellationToken));

    [RequirePermission("fin.accounts.view")]

    [HttpGet("{code}")]
    public async Task<ActionResult<PostingRuleDto>> Get(string code, CancellationToken cancellationToken) =>
        Reply(await rules.GetAsync(code, cancellationToken));

    [RequirePermission("fin.setup.edit")]

    [HttpPost]
    public async Task<ActionResult<PostingRuleDto>> Create(CreatePostingRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await rules.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fin.setup.edit")]

    [HttpPut("{code}")]
    public async Task<ActionResult<PostingRuleDto>> Update(string code, UpdatePostingRuleRequest request, CancellationToken cancellationToken) =>
        Reply(await rules.UpdateAsync(code, request, cancellationToken));

    [RequirePermission("fin.setup.approve")]

    [HttpPost("{code}/approve")]
    public async Task<ActionResult<PostingRuleDto>> Approve(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Reply(await rules.ApproveAsync(code, request, cancellationToken));

    [RequirePermission("fin.setup.approve")]

    [HttpPost("{code}/reject")]
    public async Task<ActionResult<PostingRuleDto>> Reject(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Reply(await rules.RejectAsync(code, request, cancellationToken));

    [RequirePermission("fin.setup.approve")]

    [HttpPost("{code}/return")]
    public async Task<ActionResult<PostingRuleDto>> Return(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Reply(await rules.ReturnAsync(code, request, cancellationToken));

    private ActionResult<PostingRuleDto> Reply(Result<PostingRuleDto> result) =>
        result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
