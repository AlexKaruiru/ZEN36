namespace Zen36.SharedKernel;

/// <summary>
/// A module that knows when somebody must not sign in, whatever their account says: HR, of who left or is suspended. Asked at
/// every sign-in and each time a session is renewed, so nothing has to be switched off or on again.
/// </summary>
public interface ISignInGate
{
    /// <param name="userName">In lower case.</param>
    Task<bool> IsClosedAsync(string userName, CancellationToken cancellationToken);
}
