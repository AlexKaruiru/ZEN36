using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos;
using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Application.Services;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Pos;

/// <summary>Tills, shifts, sales and cash-up posting with in-memory fakes. Real SQL and triggers need PostgreSQL (see TEST_LOG).</summary>
public sealed class PosTests
{
    private readonly Store store = new();
    private readonly FakeLedger ledger = new();
    private readonly FakeInventory inventory = new();
    private readonly Clock clock = new();
    private readonly User user = new();
    private readonly Options options = new();

    private static CancellationToken Ct => CancellationToken.None;

    private PosService Service => new(store, store, ledger, ledger, ledger, inventory, inventory, inventory, inventory, user, clock, options);

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private async Task<ShiftDto> OpenTillAsync()
    {
        Ok(await Service.CreateMethodAsync(new("cash", "Cash", PaymentKind.Cash, null), Ct));
        Ok(await Service.CreateMethodAsync(new("MPESA", "M-Pesa", PaymentKind.Mobile, "1020"), Ct));
        Ok(await Service.CreateTillAsync(new("T1", "Front till", "MAIN", "1010"), Ct));
        return Ok(await Service.OpenShiftAsync(new("t1", "cashier1", 1000m), Ct));
    }

    private static CreateSaleRequest Sale(Guid shift, string reference, IReadOnlyList<SaleLineRequest> lines, SalePaymentRequest payment) =>
        new(shift, reference, null, null, lines, [payment]);

    private static readonly SaleLineRequest Soda2 = new("SODA", "Soda 500ml", 2m, 58m, "VAT16");
    private static readonly SaleLineRequest Bread = new("BREAD", "Bread", 1m, 60m, null);

    /// <summary>Two sales (one cash with change, one mobile) and one voided sale.</summary>
    private async Task SellAsync(Guid shift)
    {
        Ok(await Service.CreateSaleAsync(Sale(shift, "T1-0001", [Soda2, Bread], new("CASH", 200m, null)), Ct));
        Ok(await Service.CreateSaleAsync(Sale(shift, "T1-0002", [Soda2 with { Quantity = 1m }], new("MPESA", 58m, "QX12AB")), Ct));
        var voided = Ok(await Service.CreateSaleAsync(Sale(shift, "T1-0003", [Bread], new("CASH", 60m, null)), Ct));
        Ok(await Service.VoidSaleAsync(voided.Sale.Id, new("Wrong item scanned"), Ct));
    }

    [Fact]
    public async Task Sale_splits_tax_gives_change_and_an_offline_resync_returns_the_first_sale()
    {
        var shift = await OpenTillAsync();
        var (sale, created) = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "T1-0001", [Soda2, Bread], new("CASH", 200m, null)), Ct));
        Assert.True(created);
        Assert.Equal(("RCPT-000001", 176m, 24m), (sale.Number, sale.Total, sale.Change));
        Assert.Equal((116m, 100m, 16m), (sale.Lines[0].Gross, sale.Lines[0].Net, sale.Lines[0].Tax));

        var (again, createdAgain) = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "T1-0001", [Bread], new("CASH", 60m, null)), Ct));
        Assert.False(createdAgain);
        Assert.Equal(sale.Id, again.Id);
        Assert.Single(store.Sales);

        Assert.Equal("pos.underpaid", (await Service.CreateSaleAsync(Sale(shift.Id, "x1", [Bread], new("CASH", 50m, null)), Ct)).Error.Code);
        Assert.Equal("pos.change_without_cash", (await Service.CreateSaleAsync(Sale(shift.Id, "x2", [Bread], new("MPESA", 70m, null)), Ct)).Error.Code);
        Assert.Equal("pos.items_not_found", (await Service.CreateSaleAsync(Sale(shift.Id, "x3", [Bread with { ItemCode = "GHOST" }], new("CASH", 60m, null)), Ct)).Error.Code);
        Assert.Equal("pos.sale_time_invalid", (await Service.CreateSaleAsync(
            Sale(shift.Id, "x4", [Bread], new("CASH", 60m, null)) with { SoldAt = clock.Now.AddHours(-1) }, Ct)).Error.Code);
        Assert.Single(store.Sales); // failed sales leave nothing and use no receipt number
        Assert.Equal("RCPT-000002", Ok(await Service.CreateSaleAsync(Sale(shift.Id, "T1-0002", [Bread], new("CASH", 60m, null)), Ct)).Sale.Number);
    }

    [Fact]
    public async Task Cash_up_posts_one_balanced_journal_and_one_stock_issue_and_retry_never_posts_twice()
    {
        var shift = await OpenTillAsync();
        await SellAsync(shift.Id);
        user.UserName = "cashier1"; // the cashier counts the drawer without being told what should be in it
        var blind = Ok(await Service.GetShiftAsync(shift.Id, Ct));
        Assert.Equal((null, null, null, 0, 2), (blind.GrossSales, blind.TaxTotal, blind.CashTaken, blind.Payments.Count, blind.SalesCount));
        Assert.Null(Assert.Single(await Service.ListShiftsAsync(null, true, Ct)).CashTaken);
        user.UserName = "supervisor1";
        var x = Ok(await Service.GetShiftAsync(shift.Id, Ct));
        Assert.Equal((2, 1, 234m, 24m, 176m), (x.SalesCount, x.VoidedCount, x.GrossSales, x.TaxTotal, x.CashTaken));

        clock.Now = clock.Now.AddHours(8);
        var z = Ok(await Service.CloseShiftAsync(shift.Id, new(1170m, "Short, recounted twice"), Ct));
        Assert.Equal((1176m, 1170m, -6m, true), (z.ExpectedCash!.Value, z.CountedCash!.Value, z.Variance!.Value, z.Posted));

        var journal = Assert.Single(ledger.Journals);
        Assert.Equal(("SHIFT-000001", $"pos:shift:{shift.Id}", "pos"), (journal.Reference!, journal.IdempotencyKey!, journal.SourceModule));
        Assert.Equal(
            [("1010", 170m, 0m), ("1020", 58m, 0m), ("2300", 0m, 24m), ("4000", 0m, 210m), ("6900", 6m, 0m)],
            journal.Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)).ToList());
        var issue = Assert.Single(inventory.Issues);
        Assert.Equal([("BREAD", 1m), ("SODA", 3m)], issue.Lines.Select(l => (l.ItemCode, l.Quantity)).ToList());
        Assert.Equal(("MAIN", "5000"), (issue.WarehouseCode, issue.ContraAccountCode));

        Ok(await Service.RetryShiftPostingAsync(shift.Id, Ct));
        Assert.Single(ledger.Journals);
        Assert.Single(inventory.Issues);

        Assert.Equal("pos.shift_closed", (await Service.CreateSaleAsync(Sale(shift.Id, "late", [Bread], new("CASH", 60m, null)), Ct)).Error.Code);
        Assert.Equal("pos.shift_closed", (await Service.VoidSaleAsync(store.Sales[0].Id, new("too late"), Ct)).Error.Code);
        Assert.Equal("pos.shift_closed", (await Service.CloseShiftAsync(shift.Id, new(1170m, null), Ct)).Error.Code);
    }

    [Fact]
    public async Task Posting_refusal_keeps_the_shift_closed_and_retry_finishes_only_what_is_missing()
    {
        options.CurrentValue.RevenueAccountCode = "";
        inventory.Refuse = "Not enough SODA in MAIN";
        var shift = await OpenTillAsync();
        await SellAsync(shift.Id);

        var z = Ok(await Service.CloseShiftAsync(shift.Id, new(1176m, null), Ct));
        Assert.Equal((ShiftStatus.Closed, false), (z.Status, z.Posted));
        Assert.Contains("Pos:RevenueAccountCode", z.PostingError);
        Assert.Contains("Not enough SODA", z.PostingError);
        Assert.Empty(ledger.Journals);

        options.CurrentValue.RevenueAccountCode = "4000";
        var half = Ok(await Service.RetryShiftPostingAsync(shift.Id, Ct));
        Assert.Equal((false, 1L), (half.Posted, half.JournalNumber!.Value));
        Assert.Single(ledger.Journals); // no variance line: counted = expected
        Assert.DoesNotContain(ledger.Journals[0].Lines, l => l.AccountCode == "6900");

        inventory.Refuse = null;
        var done = Ok(await Service.RetryShiftPostingAsync(shift.Id, Ct));
        Assert.Equal((true, null, "SI-000001"), (done.Posted, done.PostingError, done.StockIssueNumber));
        Assert.Single(ledger.Journals); // journal not posted again
    }

    [Fact]
    public async Task Setup_rules_and_one_open_shift_per_till()
    {
        var shift = await OpenTillAsync();
        Assert.Equal("pos.shift_open_on_till", (await Service.OpenShiftAsync(new("T1", "cashier2", 0m), Ct)).Error.Code);
        Assert.Equal(shift.Id, Assert.Single(await Service.ListTillsAsync(Ct)).OpenShiftId);

        Assert.Equal("pos.cash_account_rule", (await Service.CreateMethodAsync(new("CASH2", "Cash", PaymentKind.Cash, "1010"), Ct)).Error.Code);
        Assert.Equal("pos.cash_account_rule", (await Service.CreateMethodAsync(new("CARD", "Card", PaymentKind.Card, null), Ct)).Error.Code);
        Assert.Equal("pos.account_invalid", (await Service.CreateMethodAsync(new("CARD", "Card", PaymentKind.Card, "4000"), Ct)).Error.Code);
        Assert.Equal("pos.method_exists", (await Service.CreateMethodAsync(new("mpesa", "Again", PaymentKind.Mobile, "1020"), Ct)).Error.Code);
        Assert.Equal("pos.warehouse_not_found", (await Service.CreateTillAsync(new("T2", "Back", "NOPE", "1010"), Ct)).Error.Code);
        Assert.Equal("pos.till_exists", (await Service.CreateTillAsync(new("t1", "Dup", "MAIN", "1010"), Ct)).Error.Code);

        Ok(await Service.SetMethodActiveAsync("MPESA", new(false), Ct));
        Assert.Equal("pos.method_not_found", (await Service.CreateSaleAsync(Sale(shift.Id, "m1", [Bread], new("MPESA", 60m, null)), Ct)).Error.Code);
        Ok(await Service.SetTillActiveAsync("T1", new(false), Ct));
        Assert.Equal("pos.till_not_found", (await Service.OpenShiftAsync(new("T1", "cashier2", 0m), Ct)).Error.Code);
    }

    [Fact]
    public async Task A_cashier_works_only_on_shifts_in_their_own_name()
    {
        var shift = await OpenTillAsync(); // opened for cashier1
        var sale = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "a", [Bread], new("CASH", 60m, null)), Ct)).Sale;

        user.UserName = "cashier2";
        Assert.Empty(await Service.ListShiftsAsync(null, false, Ct));
        Assert.Equal("pos.shift_not_yours", (await Service.GetShiftAsync(shift.Id, Ct)).Error.Code);
        Assert.Equal("pos.shift_not_yours", (await Service.ListSalesAsync(shift.Id, Ct)).Error.Code);
        Assert.Equal("pos.shift_not_yours", (await Service.GetSaleAsync(sale.Id, Ct)).Error.Code);
        Assert.Equal("pos.shift_not_yours", (await Service.CreateSaleAsync(Sale(shift.Id, "b", [Bread], new("CASH", 60m, null)), Ct)).Error.Code);
        Assert.Equal("pos.shift_not_yours", (await Service.CloseShiftAsync(shift.Id, new(1060m, null), Ct)).Error.Code);
        Assert.Equal("pos.cashier_not_you", (await Service.OpenShiftAsync(new("T1", "cashier1", 0m), Ct)).Error.Code);

        user.UserName = "Cashier1"; // the same person, typed differently when signing in
        Assert.Single(await Service.ListShiftsAsync(null, true, Ct));
        Ok(await Service.CreateSaleAsync(Sale(shift.Id, "b", [Bread], new("CASH", 60m, null)), Ct));
        Ok(await Service.CloseShiftAsync(shift.Id, new(1120m, null), Ct));
    }

    [Fact]
    public async Task A_drawer_counted_the_next_morning_is_booked_on_the_day_selling_ended()
    {
        var shift = await OpenTillAsync();
        Ok(await Service.CreateSaleAsync(Sale(shift.Id, "a", [Bread], new("CASH", 60m, null)), Ct));
        var day = DateOnly.FromDateTime(clock.UtcNow.AddHours(3).DateTime);
        var ended = Ok(await Service.EndSellingAsync(shift.Id, Ct));
        Assert.Equal((ShiftStatus.Counting, clock.UtcNow), (ended.Status, ended.EndedAt));

        var next = Ok(await Service.OpenShiftAsync(new("T1", "cashier1", 0m), Ct)); // the till is free
        Assert.Equal("pos.shift_closed", (await Service.CreateSaleAsync(Sale(shift.Id, "b", [Bread], new("CASH", 60m, null)), Ct)).Error.Code);
        Assert.Equal("pos.shift_closed", (await Service.VoidSaleAsync(store.Sales[0].Id, new("too late"), Ct)).Error.Code);
        Assert.Equal(next.Id, Assert.Single(await Service.ListShiftsAsync("T1", true, Ct)).Id);

        clock.Now = clock.Now.AddDays(1);
        user.UserName = "cashier1";
        Assert.Null(Ok(await Service.GetShiftAsync(shift.Id, Ct)).CashTaken); // still counted blind
        var closed = Ok(await Service.CloseShiftAsync(shift.Id, new(1060m, null), Ct));
        Assert.Equal((0m, true), (closed.Variance, closed.Posted));
        Assert.Equal(day, Assert.Single(ledger.Journals).EntryDate);
    }

    [Fact]
    public async Task Till_catalog_has_the_stock_left_and_the_last_price()
    {
        var shift = await OpenTillAsync();
        var catalog = new TillCatalogService(store, inventory, inventory, inventory, ledger, clock);
        var before = Ok(await catalog.GetAsync("t1", Ct));
        Assert.Equal([("BREAD", 5m, null), ("SODA", 10m, null)], before.Items.Select(i => (i.Code, i.Quantity, i.LastPrice)).ToList());

        Ok(await Service.CreateSaleAsync(Sale(shift.Id, "a", [Soda2], new("CASH", 116m, null)), Ct));
        var soda = Ok(await catalog.GetAsync("T1", Ct)).Items.Single(i => i.Code == "SODA");
        Assert.Equal((8m, 58m, "VAT16"), (soda.Quantity, soda.LastPrice!.Value, soda.LastTaxCode));

        ledger.TaxCodes.Clear(); // switched off since: the till must not offer it again
        Assert.Null(Ok(await catalog.GetAsync("T1", Ct)).Items.Single(i => i.Code == "SODA").LastTaxCode);
        Assert.Equal("pos.till_not_found", (await catalog.GetAsync("T9", Ct)).Error.Code);
    }

    [Fact]
    public async Task A_fixed_price_is_kept_unless_the_seller_may_change_it_and_a_pack_takes_its_units_from_stock()
    {
        var shift = await OpenTillAsync();
        inventory.Soda = new("SODA", "DRINKS", "Drinks", 58m, "VAT16", ["6161100"], [new("Crate", 6m, 330m, ["6161106"])]);
        user.UserName = "cashier1"; // no permission to change prices
        Assert.Equal("pos.price_fixed", (await Service.CreateSaleAsync(Sale(shift.Id, "a", [Soda2 with { UnitPrice = 50m }], new("CASH", 200m, null)), Ct)).Error.Code);
        Assert.Equal("pos.price_fixed", (await Service.CreateSaleAsync(Sale(shift.Id, "a", [Soda2 with { TaxCode = null }], new("CASH", 200m, null)), Ct)).Error.Code);
        Assert.Equal("pos.pack_not_found", (await Service.CreateSaleAsync(Sale(shift.Id, "a", [Soda2 with { Pack = "Box" }], new("CASH", 200m, null)), Ct)).Error.Code);

        var crate = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "a", [Soda2 with { Quantity = 1m, UnitPrice = 330m, Pack = "crate" }, Bread], new("CASH", 400m, null)), Ct)).Sale;
        var line = crate.Lines[0];
        Assert.Equal(("Crate", 6m, 330m, null), (line.Pack, line.PackSize, line.Gross, line.ListPrice));
        var soda = Ok(await new TillCatalogService(store, inventory, inventory, inventory, ledger, clock).GetAsync("T1", Ct)).Items.Single(i => i.Code == "SODA");
        Assert.Equal((4m, "Drinks", 58m, "VAT16", 330m), (soda.Quantity, soda.Group, soda.Price!.Value, soda.TaxCode, soda.Packs.Single().Price!.Value));

        user.UserName = "supervisor1";
        var cheaper = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "b", [Soda2 with { Quantity = 1m, UnitPrice = 50m }], new("CASH", 50m, null)), Ct)).Sale;
        Assert.Equal(58m, cheaper.Lines[0].ListPrice);
        Ok(await Service.CloseShiftAsync(shift.Id, new(1440m, null), Ct));
        Assert.Equal([("BREAD", 1m), ("SODA", 7m)], inventory.Issues.Single().Lines.Select(l => (l.ItemCode, l.Quantity)).ToList());
    }

    [Fact]
    public async Task An_offer_comes_off_before_tax_in_its_hours_and_not_on_a_changed_price()
    {
        var shift = await OpenTillAsync();
        inventory.Soda = new("SODA", "DRINKS", "Drinks", 58m, "VAT16", [], []);
        var now = TimeOnly.FromDateTime(BusinessTime.Local(clock.Now).DateTime);
        OfferRule Half(string code, decimal percent) => new(code, "Happy hour", OfferKind.PercentOff, percent, null, null, [], ["DRINKS"]);
        inventory.Offers.Add(new(Half("LATER", 90m), now.AddMinutes(1), null));
        inventory.Offers.Add(new(Half("OVER", 90m), null, now));
        inventory.Offers.Add(new(Half("NOW", 50m), now, null));

        var sale = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "a", [Soda2, Bread], new("CASH", 118m, null)), Ct)).Sale;
        Assert.Equal((58m, 50m, 8m, 58m, "NOW", "Happy hour"),
            (sale.Lines[0].Gross, sale.Lines[0].Net, sale.Lines[0].Tax, sale.Lines[0].Discount, sale.Lines[0].OfferCode, sale.Lines[0].OfferName));
        Assert.Equal((118m, 0m, null), (sale.Total, sale.Lines[1].Discount, sale.Lines[1].OfferCode));

        user.UserName = "supervisor1";
        var changed = Ok(await Service.CreateSaleAsync(Sale(shift.Id, "b", [Soda2 with { UnitPrice = 50m }], new("CASH", 100m, null)), Ct)).Sale;
        Assert.Equal((100m, null), (changed.Total, changed.Lines[0].OfferCode));

        var catalog = Ok(await new TillCatalogService(store, inventory, inventory, inventory, ledger, clock).GetAsync("T1", Ct));
        Assert.Equal(["LATER", "NOW", "OVER"], catalog.Offers.Select(o => o.Code));
        Assert.Equal(180, catalog.UtcOffset);
    }

    private sealed class Store : IPosRepository, IPosUnitOfWork
    {
        private readonly Dictionary<string, long> counters = [];

        public List<PaymentMethod> Methods { get; } = [];

        public List<Till> Tills { get; } = [];

        public List<Shift> Shifts { get; } = [];

        public List<PosSale> Sales { get; } = [];

        public Task<IReadOnlyList<PaymentMethod>> ListMethodsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PaymentMethod>>(Methods);

        public Task<PaymentMethod?> GetMethodAsync(string code, CancellationToken cancellationToken) => Task.FromResult(Methods.SingleOrDefault(m => m.Code == code));

        public void Add(PaymentMethod method) => Methods.Add(method);

        public Task<IReadOnlyList<Till>> ListTillsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Till>>(Tills);

        public Task<Till?> GetTillAsync(string code, CancellationToken cancellationToken) => Task.FromResult(Tills.SingleOrDefault(t => t.Code == code));

        public void Add(Till till) => Tills.Add(till);

        public Task<IReadOnlyList<Shift>> ListShiftsAsync(string? tillCode, bool openOnly, string? cashier, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Shift>>(Shifts.Where(s => (tillCode == null || s.TillCode == tillCode) && (!openOnly || s.Status == ShiftStatus.Open) && (cashier == null || s.IsOf(cashier))).ToList());

        public Task<Shift?> GetShiftAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Shifts.SingleOrDefault(s => s.Id == id));

        public Task<Shift?> GetOpenShiftAsync(Guid tillId, CancellationToken cancellationToken) =>
            Task.FromResult(Shifts.SingleOrDefault(s => s.TillId == tillId && s.Status == ShiftStatus.Open));

        public void Add(Shift shift) => Shifts.Add(shift);

        public Task<IReadOnlyList<PosSale>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PosSale>>(Sales.Where(s => s.ShiftId == shiftId).ToList());

        public Task<PosSale?> GetSaleAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Sales.SingleOrDefault(s => s.Id == id));

        public Task<PosSale?> FindSaleAsync(string clientReference, CancellationToken cancellationToken) =>
            Task.FromResult(Sales.SingleOrDefault(s => s.ClientReference == clientReference));

        public void Add(PosSale sale) => Sales.Add(sale);

        public List<HeldSale> Held { get; } = [];

        public Task<IReadOnlyList<HeldSale>> ListHeldAsync(string warehouseCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HeldSale>>(Held.Where(h => h.WarehouseCode == warehouseCode && h.Status == HeldSaleStatus.Held).ToList());

        public Task<HeldSale?> GetHeldAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Held.SingleOrDefault(h => h.Id == id));

        public Task<HeldSale?> FindHeldAsync(string clientReference, CancellationToken cancellationToken) => Task.FromResult(Held.SingleOrDefault(h => h.ClientReference == clientReference));

        public void Add(HeldSale held) => Held.Add(held);

        public List<CashReason> Reasons { get; } = [];

        public List<CashMovement> Movements { get; } = [];

        public Task<IReadOnlyList<CashReason>> ListCashReasonsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CashReason>>(Reasons);

        public Task<CashReason?> GetCashReasonAsync(string code, CancellationToken cancellationToken) => Task.FromResult(Reasons.SingleOrDefault(r => r.Code == code));

        public void Add(CashReason reason) => Reasons.Add(reason);

        public Task<IReadOnlyList<CashMovement>> ListCashMovementsAsync(Guid shiftId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CashMovement>>(Movements.Where(m => m.ShiftId == shiftId).ToList());

        public Task<CashMovement?> GetCashMovementAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Movements.SingleOrDefault(m => m.Id == id));

        public void Add(CashMovement movement) => Movements.Add(movement);

        public Task<IReadOnlyDictionary<string, decimal>> SoldNotIssuedAsync(string warehouseCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, decimal>>(Sales.Where(s => s.Status == SaleStatus.Completed).SelectMany(s => s.Lines).GroupBy(l => l.ItemCode).ToDictionary(g => g.Key, g => g.Sum(l => l.Units)));

        public Task<IReadOnlyList<LastPrice>> LastPricesAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LastPrice>>(Sales.SelectMany(s => s.Lines).GroupBy(l => l.ItemCode).Select(g => new LastPrice(g.Key, g.Last().UnitPrice, g.Last().TaxCode)).ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var saved = new Dictionary<string, long>(counters);
            var sizes = (Shifts.Count, Sales.Count);
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                counters.Clear();
                foreach (var (k, v) in saved)
                {
                    counters[k] = v;
                }

                Shifts.RemoveRange(sizes.Item1, Shifts.Count - sizes.Item1);
                Sales.RemoveRange(sizes.Item2, Sales.Count - sizes.Item2);
            }

            return result;
        }

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken) =>
            Task.FromResult(counters[series] = counters.GetValueOrDefault(series) + 1);

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class FakeLedger : IPostingService, IChartOfAccounts, ITaxService, ITaxCodeList
    {
        public List<TaxCodeInfo> TaxCodes { get; } = [new("VAT16", "VAT 16%", 16m)];

        public Task<IReadOnlyList<TaxCodeInfo>> ListUsableAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<TaxCodeInfo>>(TaxCodes);

        public List<PostJournalCommand> Journals { get; } = [];

        public Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken)
        {
            Assert.Equal(command.Lines.Sum(l => l.Debit), command.Lines.Sum(l => l.Credit)); // the ledger refuses unbalanced journals
            var index = Journals.FindIndex(j => j.IdempotencyKey == command.IdempotencyKey);
            if (index < 0)
            {
                Journals.Add(command);
                index = Journals.Count - 1;
            }

            return Task.FromResult<Result<PostedJournal>>(new PostedJournal(Guid.CreateVersion7(), index + 1));
        }

        public Task<Result<PostedJournal>> PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c[0] switch { '1' => "Asset", '2' => "Liability", '4' => "Income", _ => "Expense" }, true)).ToList());

        public Task<Result<TaxCalculation>> CalculateAsync(string taxCode, decimal amount, bool inclusive, CancellationToken cancellationToken)
        {
            Assert.True(inclusive);
            var net = decimal.Round(amount / 1.16m, 2);
            return Task.FromResult<Result<TaxCalculation>>(taxCode == "VAT16"
                ? new TaxCalculation("VAT16", 16m, net, amount - net, amount, "2300", "1300")
                : Error.NotFound("ledger.tax_code_not_found", "no"));
        }
    }

    private sealed class FakeInventory : IInventoryCatalog, IStockIssuing, IStockOnHand, IItemSelling, IOffers
    {
        public List<OfferOfDay> Offers { get; } = [];

        public Task<IReadOnlyList<OfferOfDay>> OnAsync(DateOnly day, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OfferOfDay>>(Offers);

        public ItemSellingInfo Soda { get; set; } = new("SODA", null, null, null, null, [], []);

        public Task<IReadOnlyList<ItemSellingInfo>> ListAsync(IReadOnlyCollection<string>? codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ItemSellingInfo>>([Soda, new("BREAD", null, null, null, null, [], [])]);

        public Task<IReadOnlyList<StockOnHandInfo>> ListAsync(string warehouseCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockOnHandInfo>>([new("BREAD", "Bread", "loaf", 5m), new("SODA", "Soda", "btl", 10m)]);

        private readonly Dictionary<string, string> numbers = [];

        public string? Refuse { get; set; }

        public List<IssueStockCommand> Issues { get; } = [];

        public Task<IReadOnlyList<InventoryItemInfo>> GetItemsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<InventoryItemInfo>>(codes.Where(c => c is "SODA" or "BREAD").Select(c => new InventoryItemInfo(c, c, "each", true)).ToList());

        public Task<InventoryWarehouseInfo?> GetWarehouseAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult(code == "MAIN" ? new InventoryWarehouseInfo("MAIN", "Main", true) : null);

        public Task<Result<StockReceived>> IssueAsync(IssueStockCommand command, CancellationToken cancellationToken)
        {
            if (!numbers.TryGetValue(command.SourceKey, out var number))
            {
                numbers[command.SourceKey] = number = $"SI-{numbers.Count + 1:D6}";
            }

            if (Refuse is null && Issues.All(i => i.SourceKey != command.SourceKey))
            {
                Issues.Add(command);
            }

            return Task.FromResult<Result<StockReceived>>(new StockReceived(Guid.Empty, number, Refuse is null, Refuse));
        }
    }

    private sealed class User : ICurrentUser
    {
        public string? UserName { get; set; } = "supervisor1";

        public bool HasPermission(string permission) => UserName == "supervisor1";
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2027, 4, 10, 7, 0, 0, TimeSpan.Zero);

        public DateTimeOffset UtcNow => Now;
    }

    private sealed class Options : IOptionsMonitor<PosOptions>
    {
        public PosOptions CurrentValue { get; } = new() { RevenueAccountCode = "4000", CostOfSalesAccountCode = "5000", CashOverShortAccountCode = "6900" };

        public PosOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<PosOptions, string?> listener) => null;
    }
}
