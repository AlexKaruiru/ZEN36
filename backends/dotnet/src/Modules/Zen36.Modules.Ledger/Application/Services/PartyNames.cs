using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Ledger.Application.Services;

public sealed class PartyNames(ICustomerList customers, ISupplierList suppliers) : IPartyNames
{
    public async Task<IReadOnlyDictionary<string, string>> OfAsync(string kind, CancellationToken cancellationToken) => kind switch
    {
        PartyKinds.Customer => (await customers.ListNamesAsync(cancellationToken)).ToDictionary(c => c.Code, c => c.Name),
        PartyKinds.Supplier => (await suppliers.ListActiveAsync(cancellationToken)).ToDictionary(s => s.Code, s => s.Name),
        _ => new Dictionary<string, string>(),
    };
}
