namespace Zen36.SharedKernel;

/// <summary>
/// Who is making the request. Injected (scoped), never a static. <see cref="UserName"/> is null when
/// nobody is signed in; saving an audited entity then fails, so nothing is ever stamped "Guest".
/// </summary>
public interface ICurrentUser
{
    string? UserName { get; }

    bool HasPermission(string permission);
}
