using Zen36.Modules.Banking.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Banking.Application;

/// <summary>Requests for access to the core banking system.</summary>
public sealed class BankingWaiting(IBankingRepository store, ICurrentUser user) : IWaitingSource
{
    public async Task<IReadOnlyList<WaitingApproval>> WaitingAsync(bool mine, CancellationToken cancellationToken)
    {
        if (!mine && !user.HasPermission("bnk.access.approve"))
        {
            return [];
        }

        return
        [
            .. (await store.ListAsync<AccessRequest>(r => r.Status == AccessStatus.PendingApproval, cancellationToken))
                .Where(r => string.Equals(r.RequestedBy, user.UserName, StringComparison.OrdinalIgnoreCase) == mine)
                .Select(r => new WaitingApproval("bnk.access_request", r.Number, r.Name, null, null, $"/banking/approvals/{Uri.EscapeDataString(r.Number)}", r.RequestedBy, r.ModifiedAt ?? r.CreatedAt)),
        ];
    }
}
