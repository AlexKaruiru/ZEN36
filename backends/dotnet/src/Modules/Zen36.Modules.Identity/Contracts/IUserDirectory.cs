namespace Zen36.Modules.Identity.Contracts;

/// <summary>The people to choose from in another module's forms (a project's manager and team): names only.</summary>
public interface IUserDirectory
{
    /// <summary>Users who can sign in. Empty when sign-in is by an outside provider.</summary>
    Task<IReadOnlyList<UserNameInfo>> ListActiveAsync(CancellationToken cancellationToken);
}

public sealed record UserNameInfo(string UserName, string DisplayName);
