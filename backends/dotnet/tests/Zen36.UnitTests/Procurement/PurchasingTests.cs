using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Procurement;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Application.Services;
using Zen36.Modules.Procurement.Application.Validators;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Procurement;

/// <summary>
/// Order → receive → invoice (3-way match) with in-memory fakes for the proc store, AP, inventory, chart and tax.
/// Real locks, rollback, SQL and triggers need PostgreSQL (see TEST_LOG).
/// </summary>
public sealed class PurchasingTests
{
    private static readonly DateOnly Day = new(2027, 4, 1);

    private readonly Store store = new();
    private readonly FakeShipments shipments = new();
    private readonly FakeLedger ledger = new();
    private readonly FakeInventory inventory = new();
    private readonly Policy policy = new() { Required = false };
    private readonly Options options = new();

    private PurchasingService Service => new(
        store, shipments, ledger, inventory, inventory, ledger, ledger, ledger, store, new User("checker"), new Clock(), policy, options,
        new CreatePurchaseOrderRequestValidator(), new CreateGoodsReceiptRequestValidator(), new CreateSupplierInvoiceRequestValidator());

    private static CreatePurchaseOrderRequest Order(string supplier = "ACME", string? warehouse = "MAIN", params OrderLineRequest[] lines) =>
        new(supplier, Day, Day.AddDays(7), warehouse, null, null, lines.Length > 0 ? lines :
        [
            new OrderLineRequest("PAPER", null, "A4 paper", 10m, 50m, "VAT16"),
            new OrderLineRequest(null, "6200", "Delivery", 1m, 200m, "VAT16"),
        ]);

    private async Task<PurchaseOrderDto> ApprovedOrderAsync()
    {
        var order = await Service.CreateOrderAsync(Order(), CancellationToken.None);
        Assert.True(order.IsSuccess, order.IsFailure ? order.Error.Message : null);
        return order.Value;
    }

    private async Task<GoodsReceiptDto> ReceiveAsync(Guid orderId, params GoodsReceiptLineRequest[] lines)
    {
        var receipt = await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(orderId, Day.AddDays(2), null, lines), CancellationToken.None);
        Assert.True(receipt.IsSuccess, receipt.IsFailure ? receipt.Error.Message : null);
        return receipt.Value;
    }

    [Fact]
    public async Task Order_checks_supplier_items_warehouse_and_lines()
    {
        Assert.Equal("proc.supplier_not_found", (await Service.CreateOrderAsync(Order("NOBODY"), CancellationToken.None)).Error.Code);
        Assert.Equal("proc.warehouse_required", (await Service.CreateOrderAsync(Order(warehouse: null), CancellationToken.None)).Error.Code);
        Assert.Equal("proc.item_not_found", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("GHOST", null, "?", 1m, 1m, null)), CancellationToken.None)).Error.Code);
        Assert.Equal("proc.line_invalid", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("PAPER", "6200", "Both", 1m, 1m, null)), CancellationToken.None)).Error.Code);
        Assert.Equal("ledger.tax_code_not_found", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest(null, "6200", "Fee", 1m, 1m, "NOPE")), CancellationToken.None)).Error.Code);

        var service = await Service.CreateOrderAsync(Order("USDCO", null, new OrderLineRequest(null, "6200", "Consulting", 2m, 150m, null)), CancellationToken.None);
        Assert.True(service.IsSuccess); // foreign currency is fine for service lines
        Assert.Equal(300m, service.Value.NetTotal);
    }

    [Fact]
    public async Task Foreign_goods_come_in_at_the_rate_of_the_day_and_the_bills_clear_exactly_that()
    {
        var order = (await Service.CreateOrderAsync(Order("USDCO", "MAIN", new OrderLineRequest("PAPER", null, "A4 paper", 9m, 1.11m, null)), CancellationToken.None)).Value;
        ledger.Rate = null;
        var line = new GoodsReceiptLineRequest(1, 9m);
        Assert.Equal("ledger.rate_not_found", (await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(order.Id, Day, null, [line]), CancellationToken.None)).Error.Code);

        ledger.Rate = 129.55m;
        var receipt = await ReceiveAsync(order.Id, line);

        Assert.Equal((129.55m, (DateOnly?)Day.AddDays(2)), (receipt.ExchangeRate!.Value, receipt.RateDate));
        Assert.Equal((1.11m, 143.8005m), (receipt.Lines[0].UnitPrice, receipt.Lines[0].UnitCost!.Value));
        Assert.Equal(143.8005m, inventory.Calls.Single().Lines.Single().UnitCost);
        Assert.Equal(1_294.20m, store.Orders.Single().Lines[0].UnbilledValue); // 9 x 143.8005

        foreach (var (quantity, number) in new[] { (2m, "INV-1"), (2m, "INV-2"), (5m, "INV-3") })
        {
            Assert.True((await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, number, Day.AddDays(3), [new InvoiceLineRequest(1, quantity, 1.11m)]), CancellationToken.None)).IsSuccess);
        }

        Assert.Equal([287.60m, 287.60m, 719.00m], ledger.Bills.Select(b => b.Lines.Single().BaseNet!.Value)); // together what the stock was booked at
        Assert.Equal(0m, store.Orders.Single().Lines[0].UnbilledValue);
    }

    [Fact]
    public async Task Receipt_sends_stock_to_inventory_against_grni_and_invoice_books_an_ap_bill()
    {
        var order = await ApprovedOrderAsync();

        var receipt = await ReceiveAsync(order.Id, new GoodsReceiptLineRequest(1, 6m), new GoodsReceiptLineRequest(2, 1m));

        Assert.NotNull(receipt.PostedAt);
        Assert.Equal("SR-000001", receipt.StockDocumentNumber);
        var stock = Assert.Single(inventory.Calls);
        Assert.Equal($"proc:grn:{receipt.Id:N}", stock.SourceKey);
        Assert.Equal("2150", stock.ContraAccountCode);
        Assert.Equal([("PAPER", 6m, 50m)], stock.Lines.Select(l => (l.ItemCode, l.Quantity, l.UnitCost))); // the service line does not go to inventory
        Assert.Equal([6m, 1m], store.Orders.Single().Lines.Select(l => l.Received));

        var invoice = await Service.CreateInvoiceAsync(
            new CreateSupplierInvoiceRequest(order.Id, "INV-77", Day.AddDays(5), [new InvoiceLineRequest(1, 6m, 50m), new InvoiceLineRequest(2, 1m, 200m)]), CancellationToken.None);

        Assert.True(invoice.IsSuccess, invoice.IsFailure ? invoice.Error.Message : null);
        var bill = Assert.Single(ledger.Bills);
        Assert.Equal("PI-000001", bill.Reference);
        Assert.Equal("proc", bill.SourceModule);
        Assert.Equal([("2150", 6m, 50m, "VAT16"), ("6200", 1m, 200m, "VAT16")], bill.Lines.Select(l => (l.ExpenseAccountCode, l.Quantity, l.UnitPrice, l.TaxCode)));
        Assert.Equal("BILL-000001", invoice.Value.BillNumber);
        Assert.Equal([6m, 1m], store.Orders.Single().Lines.Select(l => l.Invoiced));
        Assert.Equal(OrderState.Open, store.Orders.Single().State); // 4 reams still to come
    }

    [Fact]
    public async Task Three_way_match_refuses_over_receipt_over_invoice_and_price_changes()
    {
        var order = await ApprovedOrderAsync();

        var tooMany = await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(order.Id, Day, null, [new GoodsReceiptLineRequest(1, 11m)]), CancellationToken.None);
        Assert.Equal("proc.over_receipt", tooMany.Error.Code);

        await ReceiveAsync(order.Id, new GoodsReceiptLineRequest(1, 4m));
        var notReceived = await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, "X1", Day, [new InvoiceLineRequest(1, 5m, 50m)]), CancellationToken.None);
        var otherPrice = await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, "X1", Day, [new InvoiceLineRequest(1, 4m, 55m)]), CancellationToken.None);
        var serviceNotReceived = await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, "X1", Day, [new InvoiceLineRequest(2, 1m, 200m)]), CancellationToken.None);

        Assert.Equal("proc.over_invoice", notReceived.Error.Code);
        Assert.Equal("proc.price_mismatch", otherPrice.Error.Code);
        Assert.Equal("proc.over_invoice", serviceNotReceived.Error.Code);
        Assert.Empty(ledger.Bills);
    }

    [Fact]
    public async Task Inventory_refusal_is_kept_and_a_retry_uses_the_same_source_key()
    {
        var order = await ApprovedOrderAsync();
        inventory.Refuse = "Period 2027-04 is closed.";

        var receipt = await ReceiveAsync(order.Id, new GoodsReceiptLineRequest(1, 3m));

        Assert.Equal("Period 2027-04 is closed.", receipt.PostingError);
        Assert.Null(receipt.PostedAt);
        Assert.Equal(0m, store.Orders.Single().Lines[0].Received);
        Assert.Equal("proc.posting_failed", (await Service.PostReceiptAsync(receipt.Id, CancellationToken.None)).Error.Code);
        Assert.Equal("proc.receipt_open", (await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(order.Id, Day, null, [new GoodsReceiptLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);

        inventory.Refuse = null;
        var retried = await Service.PostReceiptAsync(receipt.Id, CancellationToken.None);

        Assert.True(retried.IsSuccess);
        Assert.NotNull(retried.Value.PostedAt);
        Assert.Single(inventory.Calls.Select(c => c.SourceKey).Distinct());
        Assert.Equal(3m, store.Orders.Single().Lines[0].Received);
        Assert.Equal("proc.not_postable", (await Service.PostReceiptAsync(receipt.Id, CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task A_bill_left_by_a_lost_save_is_linked_and_a_real_duplicate_is_refused()
    {
        var order = await ApprovedOrderAsync();
        await ReceiveAsync(order.Id, new GoodsReceiptLineRequest(1, 10m), new GoodsReceiptLineRequest(2, 1m));

        ledger.Existing = new ExistingApBill(Guid.CreateVersion7(), "BILL-000009", "PI-999999", 100m, false);
        var duplicate = await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, "INV-1", Day, [new InvoiceLineRequest(1, 2m, 50m)]), CancellationToken.None);
        Assert.Equal("proc.bill_duplicate", duplicate.Error.Code);

        ledger.Existing = new ExistingApBill(Guid.CreateVersion7(), "BILL-000009", "PI-000001", 116m, false);
        var linked = await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, "INV-1", Day, [new InvoiceLineRequest(1, 2m, 50m)]), CancellationToken.None);

        Assert.True(linked.IsSuccess);
        Assert.Equal("BILL-000009", linked.Value.BillNumber);
        Assert.Empty(ledger.Bills); // no second bill
    }

    [Fact]
    public async Task Fully_invoiced_order_closes_and_cancel_needs_no_receipts()
    {
        var order = await ApprovedOrderAsync();
        await ReceiveAsync(order.Id, new GoodsReceiptLineRequest(1, 10m), new GoodsReceiptLineRequest(2, 1m));
        Assert.Equal("proc.order_has_receipts", (await Service.CancelOrderAsync(order.Id, CancellationToken.None)).Error.Code);

        await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(order.Id, "INV-9", Day, [new InvoiceLineRequest(1, 10m, 50m), new InvoiceLineRequest(2, 1m, 200m)]), CancellationToken.None);

        Assert.Equal(OrderState.Closed, store.Orders.Single().State);
        Assert.Equal("proc.order_not_open", (await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(order.Id, Day, null, [new GoodsReceiptLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);

        var early = await ApprovedOrderAsync();
        await ReceiveAsync(early.Id, new GoodsReceiptLineRequest(1, 4m));
        Assert.Equal(OrderState.Closed, (await Service.CloseOrderAsync(early.Id, CancellationToken.None)).Value.State);
        Assert.Equal("proc.order_not_open", (await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(early.Id, Day, null, [new GoodsReceiptLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);
        Assert.True((await Service.CreateInvoiceAsync(new CreateSupplierInvoiceRequest(early.Id, "INV-10", Day, [new InvoiceLineRequest(1, 4m, 50m)]), CancellationToken.None)).IsSuccess);

        var other = await ApprovedOrderAsync();
        Assert.Equal(OrderState.Cancelled, (await Service.CancelOrderAsync(other.Id, CancellationToken.None)).Value.State);
    }

    [Fact]
    public async Task Pending_order_cannot_be_received_and_grni_must_be_set()
    {
        policy.Required = true;
        var pending = (await Service.CreateOrderAsync(Order(), CancellationToken.None)).Value;
        Assert.Equal("proc.order_not_open", (await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(pending.Id, Day, null, [new GoodsReceiptLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);

        Assert.True((await Service.ApproveOrderAsync(pending.Id, null, CancellationToken.None)).IsSuccess);
        options.CurrentValue.GoodsReceivedNotInvoicedAccountCode = "";
        policy.Required = false;

        var receipt = await Service.CreateReceiptAsync(new CreateGoodsReceiptRequest(pending.Id, Day, null, [new GoodsReceiptLineRequest(1, 1m)]), CancellationToken.None);

        Assert.Equal(ProcErrors.GrniAccountNotSet, receipt.Error);
        Assert.Empty(inventory.Calls);
    }

    private sealed class FakeLedger : IPayablesService, IChartOfAccounts, ITaxService, IExchangeRateService
    {
        public decimal? Rate { get; set; } = 130m;

        public Task<Result<CurrencyConversion>> ConvertToBaseAsync(string currencyCode, decimal amount, DateOnly date, CancellationToken cancellationToken) =>
            Task.FromResult<Result<CurrencyConversion>>(Rate is { } rate
                ? new CurrencyConversion(currencyCode, amount, "KES", rate, date, amount * rate)
                : Error.Rule("ledger.rate_not_found", "no rate"));

        public List<CreateApBillCommand> Bills { get; } = [];

        public ExistingApBill? Existing { get; set; }

        public Task<Result<ApBillCreated>> CreateBillAsync(CreateApBillCommand command, CancellationToken cancellationToken)
        {
            Bills.Add(command);
            return Task.FromResult<Result<ApBillCreated>>(new ApBillCreated(Guid.CreateVersion7(), $"BILL-{Bills.Count:D6}", 0m, false));
        }

        public Task<SupplierInfo?> GetSupplierAsync(string supplierCode, CancellationToken cancellationToken) => Task.FromResult(supplierCode switch
        {
            "ACME" => new SupplierInfo("ACME", "Acme Ltd", "KES", true, true),
            "USDCO" => new SupplierInfo("USDCO", "Dollar Co", "USD", false, true),
            _ => (SupplierInfo?)null,
        });

        public Task<ExistingApBill?> FindBillAsync(string supplierCode, string supplierInvoiceNumber, CancellationToken cancellationToken) => Task.FromResult(Existing);

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c[0] switch { '2' => "Liability", '6' => "Expense", _ => "Asset" }, true)).ToList());

        public Task<Result<TaxCalculation>> CalculateAsync(string taxCode, decimal amount, bool inclusive, CancellationToken cancellationToken) =>
            Task.FromResult<Result<TaxCalculation>>(taxCode == "VAT16"
                ? new TaxCalculation("VAT16", 16m, amount, amount * 0.16m, amount * 1.16m, "2300", "1300")
                : Error.NotFound("ledger.tax_code_not_found", "no"));
    }

    private sealed class FakeInventory : IInventoryCatalog, IStockReceiving
    {
        private readonly Dictionary<string, string> numbers = [];

        public string? Refuse { get; set; }

        public List<ReceiveStockCommand> Calls { get; } = [];

        public Task<IReadOnlyList<InventoryItemInfo>> GetItemsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<InventoryItemInfo>>(codes.Where(c => c == "PAPER").Select(c => new InventoryItemInfo(c, "A4 paper", "ream", true)).ToList());

        public Task<InventoryWarehouseInfo?> GetWarehouseAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult(code == "MAIN" ? new InventoryWarehouseInfo("MAIN", "Main", true) : null);

        public Task<Result> CheckAsync(DateOnly date, IReadOnlyList<ReceiveStockLine> lines, CancellationToken cancellationToken) => Task.FromResult(Result.Success());

        public Task<Result<StockReceived>> ReceiveAsync(ReceiveStockCommand command, CancellationToken cancellationToken)
        {
            Calls.Add(command);
            if (!numbers.TryGetValue(command.SourceKey, out var number))
            {
                numbers[command.SourceKey] = number = $"SR-{numbers.Count + 1:D6}";
            }

            return Task.FromResult<Result<StockReceived>>(new StockReceived(Guid.Empty, number, Refuse is null, Refuse));
        }
    }

    private sealed class Store : IProcRepository, IProcUnitOfWork
    {
        private readonly Dictionary<string, long> counters = [];

        public List<PurchaseOrder> Orders { get; } = [];

        public List<GoodsReceipt> Receipts { get; } = [];

        public List<SupplierInvoice> Invoices { get; } = [];

        public Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(string? supplierCode, OrderState? state, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PurchaseOrder>>(Orders);

        public Task<PurchaseOrder?> GetOrderAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Orders.SingleOrDefault(o => o.Id == id));

        public void Add(PurchaseOrder order) => Orders.Add(order);

        public Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<GoodsReceipt>>(Receipts);

        public Task<GoodsReceipt?> GetReceiptAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Receipts.SingleOrDefault(r => r.Id == id));

        public Task<bool> AnyOpenReceiptAsync(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(Receipts.Any(r => r.OrderId == orderId && r.IsOpen));

        public void Add(GoodsReceipt receipt) => Receipts.Add(receipt);

        public Task<IReadOnlyList<SupplierInvoice>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SupplierInvoice>>(Invoices);

        public Task<SupplierInvoice?> GetInvoiceAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Invoices.SingleOrDefault(i => i.Id == id));

        public void Add(SupplierInvoice invoice) => Invoices.Add(invoice);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var saved = new Dictionary<string, long>(counters); // a failed transaction rolls the number counter back
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                counters.Clear();
                foreach (var (key, value) in saved)
                {
                    counters[key] = value;
                }
            }

            return result;
        }

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
        {
            counters[series] = counters.GetValueOrDefault(series) + 1;
            return Task.FromResult(counters[series]);
        }

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class Policy : IApprovalPolicy
    {
        public bool Required { get; set; }

        public bool IsRequired(string recordType) => Required;
    }

    private sealed class User(string name) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => true;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 4, 10, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<ProcurementOptions>
    {
        public ProcurementOptions CurrentValue { get; } = new() { GoodsReceivedNotInvoicedAccountCode = "2150" };

        public ProcurementOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<ProcurementOptions, string?> listener) => null;
    }
}
