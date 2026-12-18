using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;

namespace Zen36.Modules.FixedAssets.Api.Controllers;

[Route("fa/categories")]
public sealed class AssetCategoriesController(IAssetCategoryService categories) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AssetCategoryDto>>> List(CancellationToken cancellationToken) =>
        Ok(await categories.ListAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<AssetCategoryDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await categories.GetAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<AssetCategoryDto>> Create(CreateAssetCategoryRequest request, CancellationToken cancellationToken)
    {
        var result = await categories.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Affects assets registered after the change only.</summary>
    [HttpPut("{code}")]
    public async Task<ActionResult<AssetCategoryDto>> Update(string code, UpdateAssetCategoryRequest request, CancellationToken cancellationToken) =>
        Respond(await categories.UpdateAsync(code, request, cancellationToken));

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<AssetCategoryDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await categories.SetActiveAsync(code, true, cancellationToken));

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<AssetCategoryDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await categories.SetActiveAsync(code, false, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
