using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("api/v1/ledger/posting-rules")]
public sealed class PostingRulesController(IPostingRuleService rules) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PostingRuleDto>>> List(CancellationToken cancellationToken) =>
        Ok(await rules.ListAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<PostingRuleDto>> Get(string code, CancellationToken cancellationToken) =>
        Reply(await rules.GetAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<PostingRuleDto>> Create(CreatePostingRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await rules.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<PostingRuleDto>> Update(string code, UpdatePostingRuleRequest request, CancellationToken cancellationToken) =>
        Reply(await rules.UpdateAsync(code, request, cancellationToken));

    [HttpPost("{code}/approve")]
    public async Task<ActionResult<PostingRuleDto>> Approve(string code, PostingRuleDecisionRequest? request, CancellationToken cancellationToken) =>
        Reply(await rules.ApproveAsync(code, request, cancellationToken));

    [HttpPost("{code}/reject")]
    public async Task<ActionResult<PostingRuleDto>> Reject(string code, PostingRuleDecisionRequest? request, CancellationToken cancellationToken) =>
        Reply(await rules.RejectAsync(code, request, cancellationToken));

    [HttpPost("{code}/return")]
    public async Task<ActionResult<PostingRuleDto>> Return(string code, PostingRuleDecisionRequest? request, CancellationToken cancellationToken) =>
        Reply(await rules.ReturnAsync(code, request, cancellationToken));

    private ActionResult<PostingRuleDto> Reply(Result<PostingRuleDto> result) =>
        result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
