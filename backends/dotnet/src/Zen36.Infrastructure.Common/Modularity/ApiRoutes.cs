using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>
/// The one place the public API prefix lives. Controllers declare only their own part,
/// e.g. [Route("ledger/accounts")]; the convention below puts this prefix in front.
/// "v1" is the contract version: for a breaking change run v2 next to v1, don't rename this.
/// Keep in step with contracts/openapi.yaml paths and the frontend BFF.
/// </summary>
public static class ApiRoutes
{
    public const string Prefix = "api/v1";
}

/// <summary>Prefixes every controller-level route with <see cref="ApiRoutes.Prefix"/>.</summary>
internal sealed class ApiPrefixConvention(string prefix) : IApplicationModelConvention
{
    private readonly AttributeRouteModel _prefix = new(new RouteAttribute(prefix));

    public void Apply(ApplicationModel application)
    {
        foreach (var selector in application.Controllers.SelectMany(c => c.Selectors))
        {
            selector.AttributeRouteModel = selector.AttributeRouteModel is null
                ? _prefix
                : AttributeRouteModel.CombineAttributeRouteModel(_prefix, selector.AttributeRouteModel);
        }
    }
}
