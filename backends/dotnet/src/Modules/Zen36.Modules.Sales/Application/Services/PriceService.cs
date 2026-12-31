using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Services;

// Not yet: prices for services (no item), prices per unit of measure, prices with tax (point of sale),
// approval of price changes.
public sealed class PriceService(
    IPriceRepository store, ISalesUnitOfWork unitOfWork, IReceivablesService receivables, IInventoryCatalog catalog, IExchangeRateService rates, SaleOffers offers, IClock clock) : IPriceService
{
    private static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public async Task<IReadOnlyList<PriceListDto>> ListAsync(CancellationToken cancellationToken)
    {
        var terms = await store.ListTermsAsync(cancellationToken);
        return (await store.ListAsync(false, cancellationToken)).Select(l => l.ToDto(terms.Count(t => t.PriceListId == l.Id))).ToList();
    }

    public async Task<Result<PriceListPricesDto>> GetAsync(string code, CancellationToken cancellationToken) =>
        await store.GetAsync(Norm(code), false, cancellationToken) is { } list ? await WithPricesAsync(list, cancellationToken) : SalesErrors.PriceListNotFound(Norm(code));

    private async Task<PriceListPricesDto> WithPricesAsync(PriceList list, CancellationToken ct) =>
        list.WithPrices((await store.ListTermsAsync(ct)).Count(t => t.PriceListId == list.Id));

    public async Task<Result<PriceListPricesDto>> CreateAsync(CreatePriceListRequest request, CancellationToken cancellationToken)
    {
        var created = PriceList.Create(request.Code, request.Name, request.CurrencyCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var list = created.Value;
        var known = await rates.ConvertToBaseAsync(list.CurrencyCode, 1m, clock.Today, cancellationToken);
        if (known.IsFailure)
        {
            return known.Error;
        }

        return await unitOfWork.InTransactionAsync<PriceListPricesDto>(async ct =>
        {
            if (await store.GetAsync(list.Code, false, ct) is not null)
            {
                return SalesErrors.PriceListExists(list.Code);
            }

            store.Add(list);
            await SetDefaultAsync(list, request.IsDefault, ct);
            return list.WithPrices(0);
        }, cancellationToken);
    }

    public Task<Result<PriceListPricesDto>> UpdateAsync(string code, UpdatePriceListRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(code, async (list, ct) =>
        {
            var updated = list.Update(request.Name, request.IsActive);
            if (updated.IsSuccess)
            {
                await SetDefaultAsync(list, request.IsDefault, ct);
            }

            return updated;
        }, cancellationToken);

    /// <summary>Takes the place of the list that was the default: that one goes first, as the database allows one at a time.</summary>
    private async Task SetDefaultAsync(PriceList list, bool isDefault, CancellationToken ct)
    {
        if (isDefault && list.IsActive)
        {
            foreach (var other in (await store.ListAsync(true, ct)).Where(l => l.Id != list.Id && l.IsDefault && l.CurrencyCode == list.CurrencyCode))
            {
                other.SetDefault(false);
            }

            await unitOfWork.SaveChangesAsync(ct);
        }

        list.SetDefault(isDefault);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<Result<PriceListPricesDto>> SetPricesAsync(string code, SetPricesRequest request, CancellationToken cancellationToken)
    {
        if (request.Prices is not { Count: > 0 and <= PriceList.MaxChanges })
        {
            return SalesErrors.PricesRequired;
        }

        var prices = request.Prices.Select(p => p with { ItemCode = Norm(p.ItemCode) }).ToList();
        var items = prices.Select(p => p.ItemCode).Distinct().ToList();
        var known = (await catalog.GetItemsAsync(items, cancellationToken)).Select(i => i.Code).ToHashSet();
        if (items.Find(i => !known.Contains(i)) is { } unknown)
        {
            return SalesErrors.ItemNotFound(unknown);
        }

        return await ChangeAsync(code, async (list, ct) =>
        {
            foreach (var p in prices)
            {
                var set = list.SetPrice(p.ItemCode, p.MinQuantity, p.EffectiveFrom, p.UnitPrice);
                if (set.IsFailure)
                {
                    return set;
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }

    public Task<Result<PriceListPricesDto>> RemovePriceAsync(string code, Guid priceId, CancellationToken cancellationToken) =>
        ChangeAsync(code, async (list, ct) =>
        {
            if (!list.RemovePrice(priceId))
            {
                return SalesErrors.PriceNotFound(priceId);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

    private Task<Result<PriceListPricesDto>> ChangeAsync(string code, Func<PriceList, CancellationToken, Task<Result>> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<PriceListPricesDto>(async ct =>
        {
            if (await store.GetAsync(Norm(code), false, ct) is not { } found)
            {
                return SalesErrors.PriceListNotFound(Norm(code));
            }

            await unitOfWork.LockAsync<PriceList>([found.Id], ct);
            var list = (await store.GetAsync(found.Code, true, ct))!;
            var done = await change(list, ct);
            return done.IsFailure ? done.Error : await WithPricesAsync(list, ct);
        }, cancellationToken);

    public async Task<IReadOnlyList<CustomerTermsDto>> ListTermsAsync(CancellationToken cancellationToken)
    {
        var codes = (await store.ListAsync(false, cancellationToken)).ToDictionary(l => l.Id, l => l.Code);
        return (await store.ListTermsAsync(cancellationToken)).OrderBy(t => t.CustomerCode, StringComparer.Ordinal)
            .Select(t => new CustomerTermsDto(t.CustomerCode, t.PriceListId is { } id ? codes[id] : null, t.DiscountPercent)).ToList();
    }

    public async Task<Result<CustomerTermsDto>> SetTermsAsync(string customerCode, SetCustomerTermsRequest request, CancellationToken cancellationToken)
    {
        if (await receivables.GetCustomerAsync(customerCode, cancellationToken) is not { } customer)
        {
            return SalesErrors.CustomerNotFound(customerCode);
        }

        PriceList? list = null;
        if (!string.IsNullOrWhiteSpace(request.PriceListCode))
        {
            list = await store.GetAsync(Norm(request.PriceListCode), false, cancellationToken);
            if (list is null)
            {
                return SalesErrors.PriceListNotFound(Norm(request.PriceListCode));
            }

            if (!list.IsActive || list.CurrencyCode != customer.CurrencyCode)
            {
                return SalesErrors.PriceListIsFixed;
            }
        }

        var terms = await store.GetTermsAsync(customer.Code, true, cancellationToken);
        var isNew = terms is null;
        terms ??= new CustomerTerms(customer.Code);
        var set = terms.Set(list?.Id, request.DiscountPercent);
        if (set.IsFailure)
        {
            return set.Error;
        }

        if (list is null && request.DiscountPercent == 0)
        {
            if (!isNew)
            {
                store.Remove(terms);
            }
        }
        else if (isNew)
        {
            store.Add(terms);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CustomerTermsDto(customer.Code, list?.Code, request.DiscountPercent);
    }

    public async Task<Result<SalePricesDto>> ProposeAsync(string? customerCode, string? currencyCode, DateOnly date, CancellationToken cancellationToken)
    {
        var currency = Norm(currencyCode);
        string? customer = null;
        if (!string.IsNullOrWhiteSpace(customerCode))
        {
            if (await receivables.GetCustomerAsync(customerCode, cancellationToken) is not { } found)
            {
                return SalesErrors.CustomerNotFound(customerCode);
            }

            (customer, currency) = (found.Code, found.CurrencyCode);
        }

        var prices = await ForAsync(customer, currency, date, cancellationToken);
        return new SalePricesDto(
            prices.List?.Code, prices.List?.Name, prices.DiscountPercent,
            prices.Prices.OrderBy(p => p.ItemCode, StringComparer.Ordinal).ThenBy(p => p.MinQuantity).Select(p => new SalePriceDto(p.ItemCode, p.MinQuantity, p.UnitPrice)).ToList(),
            (await offers.ForAsync(currency, date, cancellationToken)).Select(o => new SaleOfferDto(o.Code, o.Name, o.Kind, o.Value, o.Quantity, o.FreeQuantity, o.Items)).ToList());
    }

    public async Task<PricesFor> ForAsync(string? customerCode, string currencyCode, DateOnly date, CancellationToken cancellationToken)
    {
        var terms = customerCode is null ? null : await store.GetTermsAsync(customerCode, false, cancellationToken);
        var own = terms?.PriceListId is { } id ? await store.GetAsync(id, cancellationToken) : null;
        if (own is { IsActive: false } || own?.CurrencyCode != currencyCode)
        {
            own = null; // switched off, or the customer's currency was changed
        }

        var standard = (await store.ListAsync(false, cancellationToken)).FirstOrDefault(l => l.IsDefault && l.IsActive && l.CurrencyCode == currencyCode);
        if (standard is not null)
        {
            standard = standard.Id == own?.Id ? null : await store.GetAsync(standard.Id, cancellationToken);
        }

        var prices = own?.On(date).ToList() ?? [];
        var has = prices.Select(p => p.ItemCode).ToHashSet(); // an item is priced by one list, all its quantities
        prices.AddRange(standard?.On(date).Where(p => !has.Contains(p.ItemCode)) ?? []);
        return new PricesFor(own ?? standard, terms?.DiscountPercent ?? 0, prices);
    }
}
