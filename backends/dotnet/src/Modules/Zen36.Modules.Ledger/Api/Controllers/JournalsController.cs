using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("api/v1/ledger/journals")]
public sealed class JournalsController(IJournalService journals) : ApiControllerBase
{
    [HttpPost]
    public async Task<ActionResult<JournalEntryDto>> Post(PostJournalRequest request, CancellationToken cancellationToken)
    {
        var result = await journals.PostAsync(request, cancellationToken);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value) : ToProblem(result.Error);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<JournalEntryDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await journals.GetAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
    }

    [HttpPost("by-rule")]
    public async Task<ActionResult<JournalEntryDto>> PostByRule(PostByRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await journals.PostByRuleAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/reverse")]
    public async Task<ActionResult<JournalEntryDto>> Reverse(Guid id, ReverseJournalRequest request, CancellationToken cancellationToken)
    {
        var result = await journals.ReverseAsync(id, request, cancellationToken);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value) : ToProblem(result.Error);
    }
}
