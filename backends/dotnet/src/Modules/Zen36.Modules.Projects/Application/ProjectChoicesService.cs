using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Projects.Application;

/// <summary>What the project forms offer, for users who may see neither the ledger nor the user list.</summary>
public sealed class ProjectChoicesService(ICustomerList customers, IAccountList accounts, ITaxCodeList taxCodes, IUserDirectory users, IOrganisation organisation, ICurrentUser currentUser)
{
    public async Task<ProjectChoicesDto> GetAsync(CancellationToken cancellationToken) => new(
        [.. (await customers.ListNamesAsync(cancellationToken)).Where(c => c.IsActive).Select(c => new ProjectChoiceDto(c.Code, c.Name))],
        [.. (await accounts.ListActiveAsync(cancellationToken)).Where(a => a.Type == "Income").Select(a => new ProjectChoiceDto(a.Code, a.Name))],
        [.. (await taxCodes.ListUsableAsync(cancellationToken)).Select(t => new ProjectChoiceDto(t.Code, t.Name))],
        [.. (await users.ListActiveAsync(cancellationToken)).Select(u => new ProjectChoiceDto(u.UserName, u.DisplayName))],
        [.. (await organisation.ListAsync(cancellationToken)).Where(u => u is { IsActive: true, Kind: "Branch" } && currentUser.CanSeeOrgUnit(u.Code)).Select(u => new ProjectChoiceDto(u.Code, u.Name))]);
}
