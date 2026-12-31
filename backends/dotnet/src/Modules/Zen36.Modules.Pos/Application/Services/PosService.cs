using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Application.Services;

/// <summary>
/// Tills, payment methods, shifts with cash-up, and sales (receipts). Each sale splits tax per line when sold; nothing
/// reaches the ledger per receipt. Closing a shift posts one journal (drawer cash, other payment accounts, revenue,
/// output tax, cash over/short) and issues the shift's stock once, both idempotent on the shift id, so a refusal can be retried.
/// </summary>
// Not yet: refunds/returns after cash-up, price lists, customers on account (AR),
// receipt printing templates, loyalty, device registration for offline tills.
public sealed class PosService(
    IPosRepository store,
    IPosUnitOfWork unitOfWork,
    IPostingService posting,
    IChartOfAccounts chart,
    ITaxService taxes,
    IInventoryCatalog catalog,
    IItemSelling selling,
    IOffers offers,
    IStockIssuing issuing,
    ICurrentUser currentUser,
    IClock clock,
    IOptionsMonitor<PosOptions> options) : IPosService
{
    public const string SourceModule = "pos";

    /// <summary>With it a user sees, sells on and closes every shift; without it only the shifts opened in their own name.</summary>
    public const string AllShifts = "pos.shifts.view_all";

    /// <summary>With it a user may sell an item that has a fixed price at another price or tax.</summary>
    public const string ChangePrices = "pos.prices.change";

    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<PaymentMethodDto>> ListMethodsAsync(CancellationToken cancellationToken) =>
        (await store.ListMethodsAsync(cancellationToken)).Select(m => m.ToDto()).ToList();

    public async Task<Result<PaymentMethodDto>> CreateMethodAsync(CreatePaymentMethodRequest r, CancellationToken cancellationToken)
    {
        var created = PaymentMethod.Create(r.Code, r.Name, r.Kind, r.AccountCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var method = created.Value;
        if (method.AccountCode is { } account && !await IsAssetAccountAsync(account, cancellationToken))
        {
            return PosErrors.AccountInvalid(account);
        }

        if (await store.GetMethodAsync(method.Code, cancellationToken) is not null)
        {
            return PosErrors.MethodExists(method.Code);
        }

        store.Add(method);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? method.ToDto() : PosErrors.MethodExists(method.Code);
    }

    public async Task<Result<PaymentMethodDto>> SetMethodActiveAsync(string code, SetActiveRequest request, CancellationToken cancellationToken)
    {
        if (await store.GetMethodAsync(code.Trim().ToUpperInvariant(), cancellationToken) is not { } method)
        {
            return PosErrors.MethodNotFound(code);
        }

        method.SetActive(request.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return method.ToDto();
    }

    public async Task<IReadOnlyList<TillDto>> ListTillsAsync(CancellationToken cancellationToken)
    {
        var open = (await store.ListShiftsAsync(null, true, null, cancellationToken)).ToDictionary(s => s.TillId, s => s.Id);
        return (await store.ListTillsAsync(cancellationToken)).Select(t => t.ToDto(open.TryGetValue(t.Id, out var s) ? s : null)).ToList();
    }

    public async Task<Result<TillDto>> CreateTillAsync(CreateTillRequest r, CancellationToken cancellationToken)
    {
        var created = Till.Create(r.Code, r.Name, r.WarehouseCode, r.CashAccountCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var till = created.Value;
        if (await catalog.GetWarehouseAsync(till.WarehouseCode, cancellationToken) is not { IsActive: true })
        {
            return Error.NotFound("pos.warehouse_not_found", $"Warehouse {till.WarehouseCode} was not found or is inactive.");
        }

        if (!await IsAssetAccountAsync(till.CashAccountCode, cancellationToken))
        {
            return PosErrors.AccountInvalid(till.CashAccountCode);
        }

        if (await store.GetTillAsync(till.Code, cancellationToken) is not null)
        {
            return PosErrors.TillExists(till.Code);
        }

        store.Add(till);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? till.ToDto(null) : PosErrors.TillExists(till.Code);
    }

    public async Task<Result<TillDto>> SetTillActiveAsync(string code, SetActiveRequest request, CancellationToken cancellationToken)
    {
        if (await store.GetTillAsync(code.Trim().ToUpperInvariant(), cancellationToken) is not { } till)
        {
            return PosErrors.TillNotFound(code);
        }

        till.SetActive(request.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return till.ToDto((await store.GetOpenShiftAsync(till.Id, cancellationToken))?.Id);
    }

    public async Task<IReadOnlyList<ShiftDto>> ListShiftsAsync(string? tillCode, bool openOnly, CancellationToken cancellationToken)
    {
        var shifts = await store.ListShiftsAsync(string.IsNullOrWhiteSpace(tillCode) ? null : tillCode.Trim().ToUpperInvariant(), openOnly,
            currentUser.HasPermission(AllShifts) ? null : currentUser.UserName ?? string.Empty, cancellationToken);
        var result = new List<ShiftDto>(shifts.Count);
        foreach (var shift in shifts)
        {
            result.Add(shift.ToDto(await store.ListSalesAsync(shift.Id, cancellationToken), CountsBlind(shift)));
        }

        return result;
    }

    public async Task<Result<ShiftDto>> GetShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetShiftAsync(id, false, cancellationToken) is not { } shift)
        {
            return PosErrors.ShiftNotFound(id);
        }

        return MayUse(shift) ? shift.ToDto(await store.ListSalesAsync(id, cancellationToken), CountsBlind(shift)) : PosErrors.ShiftNotYours(shift.Number);
    }

    public Task<Result<ShiftDto>> OpenShiftAsync(OpenShiftRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ShiftDto>(async ct =>
        {
            var code = (r.TillCode ?? string.Empty).Trim().ToUpperInvariant();
            if (await store.GetTillAsync(code, ct) is not { IsActive: true } till)
            {
                return PosErrors.TillNotFound(code);
            }

            if (!currentUser.HasPermission(AllShifts) && !string.Equals(r.Cashier?.Trim(), currentUser.UserName, StringComparison.OrdinalIgnoreCase))
            {
                return PosErrors.CashierNotYou;
            }

            await unitOfWork.LockAsync<Till>([till.Id], ct);
            if (await store.GetOpenShiftAsync(till.Id, ct) is not null)
            {
                return PosErrors.ShiftOpenOnTill(till.Code);
            }

            var number = $"SHIFT-{await unitOfWork.NextNumberAsync("SHIFT", ct):D6}";
            var opened = Shift.Open(number, till, r.Cashier!, r.OpeningFloat, clock.UtcNow);
            if (opened.IsFailure)
            {
                return opened.Error;
            }

            store.Add(opened.Value);
            if (!await unitOfWork.TrySaveChangesAsync(ct))
            {
                return PosErrors.ShiftOpenOnTill(till.Code);
            }

            return opened.Value.ToDto([]);
        }, cancellationToken);

    /// <summary>Ends selling, so that the next cashier can open the till; the drawer is counted later.</summary>
    public Task<Result<ShiftDto>> EndSellingAsync(Guid id, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ShiftDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([id], ct);
            if (await store.GetShiftAsync(id, true, ct) is not { } shift)
            {
                return PosErrors.ShiftNotFound(id);
            }

            if (!MayUse(shift))
            {
                return PosErrors.ShiftNotYours(shift.Number);
            }

            var ended = shift.EndSelling(clock.UtcNow);
            if (ended.IsFailure)
            {
                return ended.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return shift.ToDto(await store.ListSalesAsync(id, ct), CountsBlind(shift));
        }, cancellationToken);

    /// <summary>Cash-up: count, close, then post the shift (a posting refusal leaves the shift closed with PostingError; retry with RetryShiftPostingAsync).</summary>
    public async Task<Result<ShiftDto>> CloseShiftAsync(Guid id, CloseShiftRequest request, CancellationToken cancellationToken)
    {
        var closed = await unitOfWork.InTransactionAsync<bool>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([id], ct);
            if (await store.GetShiftAsync(id, true, ct) is not { } shift)
            {
                return PosErrors.ShiftNotFound(id);
            }

            if (!MayUse(shift))
            {
                return PosErrors.ShiftNotYours(shift.Number);
            }

            var sales = await store.ListSalesAsync(id, ct);
            var done = shift.Close(request.CountedCash, sales.Where(s => s.Status == SaleStatus.Completed).Sum(s => s.CashTaken), request.Note, clock.UtcNow);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);

        return closed.IsFailure ? closed.Error : await PostShiftAsync(id, cancellationToken);
    }

    public Task<Result<ShiftDto>> RetryShiftPostingAsync(Guid id, CancellationToken cancellationToken) => PostShiftAsync(id, cancellationToken);

    public async Task<Result<IReadOnlyList<SaleDto>>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        if (await store.GetShiftAsync(shiftId, false, cancellationToken) is not { } shift)
        {
            return PosErrors.ShiftNotFound(shiftId);
        }

        if (!MayUse(shift))
        {
            return PosErrors.ShiftNotYours(shift.Number);
        }

        return (await store.ListSalesAsync(shiftId, cancellationToken)).Select(s => s.ToDto()).ToList();
    }

    public async Task<Result<SaleDto>> GetSaleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetSaleAsync(id, false, cancellationToken) is not { } sale)
        {
            return PosErrors.SaleNotFound(id);
        }

        var shift = (await store.GetShiftAsync(sale.ShiftId, false, cancellationToken))!;
        return MayUse(shift) ? sale.ToDto() : PosErrors.ShiftNotYours(shift.Number);
    }

    public async Task<Result<(SaleDto Sale, bool Created)>> CreateSaleAsync(CreateSaleRequest r, CancellationToken cancellationToken)
    {
        var reference = r.ClientReference?.Trim() ?? string.Empty;
        if (reference.Length > 0 && await store.FindSaleAsync(reference, cancellationToken) is { } synced)
        {
            return (synced.ToDto(), false);
        }

        var result = await unitOfWork.InTransactionAsync<(SaleDto, bool)>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([r.ShiftId], ct);
            if (await store.GetShiftAsync(r.ShiftId, false, ct) is not { } shift)
            {
                return PosErrors.ShiftNotFound(r.ShiftId);
            }

            if (!MayUse(shift))
            {
                return PosErrors.ShiftNotYours(shift.Number);
            }

            var now = clock.UtcNow;
            var soldAt = r.SoldAt ?? now;
            if (shift.Status == ShiftStatus.Open && (soldAt < shift.OpenedAt || soldAt > now + ClockSkew))
            {
                return PosErrors.SaleTimeInvalid(shift.Number);
            }

            var lines = await BuildLinesAsync(r.Lines ?? [], soldAt, ct);
            if (lines.IsFailure)
            {
                return lines.Error;
            }

            var payments = await BuildPaymentsAsync(r.Payments ?? [], ct);
            if (payments.IsFailure)
            {
                return payments.Error;
            }

            var number = $"RCPT-{await unitOfWork.NextNumberAsync("RCPT", ct):D6}";
            var created = PosSale.Create(number, shift, reference, soldAt, r.CustomerName, lines.Value, payments.Value);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            if (!await unitOfWork.TrySaveChangesAsync(ct))
            {
                // The same client reference was synced at the same moment by another request.
                return await store.FindSaleAsync(reference, ct) is { } first ? (first.ToDto(), false) : PosErrors.TextInvalid;
            }

            return (created.Value.ToDto(), true);
        }, cancellationToken);
        return result.IsFailure ? result.Error : result.Value;
    }

    public Task<Result<SaleDto>> VoidSaleAsync(Guid id, VoidSaleRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<SaleDto>(async ct =>
        {
            if (await store.GetSaleAsync(id, false, ct) is not { } found)
            {
                return PosErrors.SaleNotFound(id);
            }

            await unitOfWork.LockAsync<Shift>([found.ShiftId], ct);
            var shift = (await store.GetShiftAsync(found.ShiftId, false, ct))!;
            var sale = (await store.GetSaleAsync(id, true, ct))!;
            var voided = sale.Void(shift, request.Reason);
            if (voided.IsFailure)
            {
                return voided.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return sale.ToDto();
        }, cancellationToken);

    private async Task<Result<IReadOnlyList<PosSaleLine>>> BuildLinesAsync(IReadOnlyList<SaleLineRequest> requests, DateTimeOffset soldAt, CancellationToken ct)
    {
        var codes = requests.Select(l => (l.ItemCode ?? string.Empty).Trim().ToUpperInvariant()).Distinct().ToList();
        var items = (await catalog.GetItemsAsync(codes, ct)).Where(i => i.IsActive).Select(i => i.Code.ToUpperInvariant()).ToHashSet();
        var missing = codes.Where(c => !items.Contains(c)).ToList();
        if (missing.Count > 0)
        {
            return PosErrors.ItemsNotFound(missing);
        }

        var how = (await selling.ListAsync(codes, ct)).ToDictionary(s => s.ItemCode);
        var lines = new List<PosSaleLine>(requests.Count);
        foreach (var (request, index) in requests.Select((l, i) => (l, i)))
        {
            var item = how[request.ItemCode!.Trim().ToUpperInvariant()];
            var packName = string.IsNullOrWhiteSpace(request.Pack) ? null : request.Pack.Trim();
            var pack = packName is null ? null : item.Packs.FirstOrDefault(p => p.Name.Equals(packName, StringComparison.OrdinalIgnoreCase));
            if (packName is not null && pack is null)
            {
                return PosErrors.PackNotFound(item.ItemCode, packName);
            }

            var price = pack is null ? item.Price : pack.Price;
            var taxCode = string.IsNullOrWhiteSpace(request.TaxCode) ? null : request.TaxCode.Trim();
            var changed = price is not null && (price != request.UnitPrice || !string.Equals(taxCode, item.TaxCode, StringComparison.OrdinalIgnoreCase));
            if (changed && !currentUser.HasPermission(ChangePrices))
            {
                return PosErrors.PriceFixed(item.ItemCode, price!.Value);
            }

            var line = PosSaleLine.Create(
                index + 1, request.ItemCode!, request.Description, request.Quantity, request.UnitPrice, pack?.Name, pack?.Quantity ?? 1m, changed ? price : null);
            if (line.IsFailure)
            {
                return line.Error;
            }

            lines.Add(line.Value);
        }

        await ApplyOffersAsync(lines, how, soldAt, ct);
        foreach (var (line, request) in lines.Zip(requests).Where(l => !string.IsNullOrWhiteSpace(l.Second.TaxCode) && l.First.Gross > 0))
        {
            var tax = await taxes.CalculateAsync(request.TaxCode!.Trim(), line.Gross, inclusive: true, ct);
            if (tax.IsFailure)
            {
                return tax.Error;
            }

            line.ApplyTax(tax.Value.TaxCode, tax.Value.Net, tax.Value.Tax, tax.Value.OutputAccountCode);
        }

        return lines;
    }

    /// <summary>The offers of the moment it was sold, also when the till sends it later. A price the cashier changed is the last word: no offer on top.</summary>
    private async Task ApplyOffersAsync(List<PosSaleLine> lines, Dictionary<string, ItemSellingInfo> how, DateTimeOffset soldAt, CancellationToken ct)
    {
        var time = TimeOnly.FromDateTime(BusinessTime.Local(soldAt).DateTime);
        var running = (await offers.OnAsync(BusinessTime.DayOf(soldAt), ct)).Where(o => o.RunsAt(time)).Select(o => o.Rule).ToList();
        var open = lines.Where(l => l.ListPrice is null).ToList();
        var applied = OfferEngine.Apply(running, open.Select(l => new OfferLine(l.ItemCode, how[l.ItemCode].GroupCode, l.Quantity, l.UnitPrice, l.Pack is not null)).ToList());
        foreach (var (line, offer) in open.Zip(applied))
        {
            if (offer is not null)
            {
                line.ApplyOffer(offer.Offer.Code, offer.Offer.Name, offer.Discount);
            }
        }
    }

    private async Task<Result<IReadOnlyList<PosPayment>>> BuildPaymentsAsync(IReadOnlyList<SalePaymentRequest> requests, CancellationToken ct)
    {
        var payments = new List<PosPayment>(requests.Count);
        foreach (var p in requests)
        {
            var code = (p.MethodCode ?? string.Empty).Trim().ToUpperInvariant();
            if (await store.GetMethodAsync(code, ct) is not { IsActive: true } method)
            {
                return PosErrors.MethodNotFound(code);
            }

            var reference = PosErrors.Clean(p.Reference, 100, out var ok);
            if (!ok)
            {
                return PosErrors.TextInvalid;
            }

            if (p.Amount <= 0 || !PosErrors.Money(p.Amount))
            {
                return PosErrors.AmountInvalid;
            }

            payments.Add(new PosPayment(method.Code, method.Kind, method.AccountCode, p.Amount, reference));
        }

        return payments;
    }

    /// <summary>
    /// One journal per shift: Dr drawer cash (counted - float), Dr each other payment account, Cr revenue (net),
    /// Cr output tax per account, Cr/Dr cash over/short (variance). It balances because paid - change = gross.
    /// Then one stock issue of everything sold, at cost. Both keyed "pos:shift:&lt;id&gt;", so retrying never posts twice.
    /// </summary>
    private async Task<Result<ShiftDto>> PostShiftAsync(Guid id, CancellationToken cancellationToken) =>
        await unitOfWork.InTransactionAsync<ShiftDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([id], ct);
            if (await store.GetShiftAsync(id, true, ct) is not { } shift)
            {
                return PosErrors.ShiftNotFound(id);
            }

            var sales = await store.ListSalesAsync(id, ct);
            if (shift.Status != ShiftStatus.Closed)
            {
                return PosErrors.ShiftNotClosed(shift.Number);
            }

            if (shift.Posted)
            {
                return shift.ToDto(sales);
            }

            var till = (await store.ListTillsAsync(ct)).Single(t => t.Id == shift.TillId);
            var done = sales.Where(s => s.Status == SaleStatus.Completed).ToList();
            var date = BusinessTime.DayOf((shift.EndedAt ?? shift.ClosedAt)!.Value);
            var key = $"pos:shift:{shift.Id}";
            var o = options.CurrentValue;
            var errors = new List<string>();

            var journalDone = shift.JournalNumber is not null;
            long? journalNumber = null;
            if (!journalDone)
            {
                var lines = JournalLines(shift, till, done, await store.ListCashMovementsAsync(id, ct), o, errors);
                if (errors.Count == 0)
                {
                    if (lines.Count == 0)
                    {
                        journalDone = true;
                    }
                    else
                    {
                        var posted = await posting.PostAsync(
                            new PostJournalCommand(date, shift.Number, $"POS shift {shift.Number} till {shift.TillCode}", lines, SourceModule, key), ct);
                        if (posted.IsSuccess)
                        {
                            (journalDone, journalNumber) = (true, posted.Value.Number);
                        }
                        else
                        {
                            errors.Add("Ledger: " + posted.Error.Message);
                        }
                    }
                }
            }

            var stockDone = shift.StockIssueNumber is not null;
            string? issueNumber = null;
            var items = done.SelectMany(s => s.Lines).GroupBy(l => l.ItemCode).Select(g => new IssueStockLine(g.Key, g.Sum(l => l.Units))).OrderBy(l => l.ItemCode).ToList();
            if (!stockDone && items.Count == 0)
            {
                stockDone = true;
            }
            else if (!stockDone && string.IsNullOrWhiteSpace(o.CostOfSalesAccountCode))
            {
                errors.Add("Set Pos:CostOfSalesAccountCode.");
            }
            else if (!stockDone)
            {
                var issued = await issuing.IssueAsync(
                    new IssueStockCommand(key, SourceModule, currentUser.UserName ?? shift.Cashier, date, till.WarehouseCode, o.CostOfSalesAccountCode, shift.Number, items), ct);
                if (issued.IsFailure)
                {
                    errors.Add("Stock: " + issued.Error.Message);
                }
                else if (!issued.Value.Posted)
                {
                    errors.Add("Stock: " + (issued.Value.PostingError ?? "not posted"));
                }
                else
                {
                    (stockDone, issueNumber) = (true, issued.Value.Number);
                }
            }

            shift.RecordPosting(journalNumber, issueNumber, journalDone, stockDone, errors.Count == 0 ? null : string.Join(" ", errors));
            await unitOfWork.SaveChangesAsync(ct);
            return shift.ToDto(sales);
        }, cancellationToken);

    private static List<PostingLine> JournalLines(Shift shift, Till till, IReadOnlyList<PosSale> sales, IReadOnlyList<CashMovement> movements, PosOptions o, List<string> errors)
    {
        var amounts = new Dictionary<string, decimal>(); // + debit, - credit
        void Add(string? account, decimal amount, string missing)
        {
            if (amount == 0)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(account))
            {
                errors.Add(missing);
                return;
            }

            amounts[account] = amounts.GetValueOrDefault(account) + amount;
        }

        Add(till.CashAccountCode, shift.CountedCash!.Value - shift.OpeningFloat, "Till has no cash account.");
        foreach (var p in sales.SelectMany(s => s.Payments).Where(p => p.Kind != PaymentKind.Cash))
        {
            Add(p.AccountCode, p.Amount, $"Payment method {p.MethodCode} has no account.");
        }

        var lines = sales.SelectMany(s => s.Lines).ToList();
        Add(o.RevenueAccountCode, -lines.Sum(l => l.Net), "Set Pos:RevenueAccountCode.");
        foreach (var g in lines.Where(l => l.Tax != 0).GroupBy(l => l.OutputTaxAccountCode))
        {
            Add(g.Key, -g.Sum(l => l.Tax), $"Tax code {g.First().TaxCode} has no output tax account.");
        }

        foreach (var m in movements.Where(m => !m.IsVoided))
        {
            Add(m.AccountCode, m.Direction == CashDirection.Out ? m.Amount : -m.Amount, $"Cash reason {m.ReasonCode} has no account.");
        }

        Add(o.CashOverShortAccountCode, -shift.Variance!.Value, "Set Pos:CashOverShortAccountCode.");
        return amounts.Where(a => a.Value != 0).OrderBy(a => a.Key)
            .Select(a => new PostingLine(a.Key, a.Value > 0 ? a.Value : 0m, a.Value < 0 ? -a.Value : 0m, $"POS {shift.Number}"))
            .ToList();
    }

    private bool MayUse(Shift shift) => shift.IsOf(currentUser.UserName) || currentUser.HasPermission(AllShifts);

    private bool CountsBlind(Shift shift) => shift.Status != ShiftStatus.Closed && !currentUser.HasPermission(AllShifts);

    private async Task<bool> IsAssetAccountAsync(string code, CancellationToken ct) =>
        (await chart.GetAsync([code], ct)).SingleOrDefault(a => a.Code == code) is { IsActive: true, Type: "Asset" };
}
