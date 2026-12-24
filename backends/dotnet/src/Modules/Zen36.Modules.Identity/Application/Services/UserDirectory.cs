using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Contracts;

namespace Zen36.Modules.Identity.Application.Services;

public sealed class UserDirectory(IIdentityRepository store) : IUserDirectory
{
    public async Task<IReadOnlyList<UserNameInfo>> ListActiveAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListUsersAsync(cancellationToken)).Where(u => u.CanSignIn).Select(u => new UserNameInfo(u.UserName, u.DisplayName))];
}
