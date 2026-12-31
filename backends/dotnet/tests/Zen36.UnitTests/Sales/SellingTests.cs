using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Application.Services;
using Zen36.Modules.Sales.Application.Validators;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Sales;

/// <summary>
/// Order → deliver → invoice with in-memory fakes for the sales store, AR, inventory, chart and tax.
/// Real locks, rollback, SQL and triggers need PostgreSQL (see TEST_LOG).
/// </summary>
public sealed partial class SellingTests
{
    private static readonly DateOnly Day = new(2027, 5, 3);

    private readonly Store store = new();
    private readonly FakeLedger ledger = new();
    private readonly FakeInventory inventory = new();
    private readonly Policy policy = new() { Required = false };
    private readonly Options options = new();
    private readonly User user = new("checker");

    private readonly Quotes quotes = new();
    private readonly Prices prices = new();

    private PriceService Pricing => new(prices, store, ledger, inventory, new Rates(), Offers, new Clock());

    private SaleOffers Offers => new(inventory, inventory, ledger, ledger);

    private SaleLineChecks Checks => new(inventory, ledger, ledger);

    private OrderChecks Orders => new(store, ledger, ledger, inventory, new Clock(), options);

    private SellingService Service => new(
        store, ledger, Checks, Offers, Orders, Pricing, quotes, inventory, ledger, store, user, new Clock(), policy, options,
        new CreateSalesOrderRequestValidator(), new CreateDeliveryRequestValidator(), new CreateSalesInvoiceRequestValidator());

    private static CreateSalesOrderRequest Order(string customer = "SHOP", string? warehouse = "MAIN", params OrderLineRequest[] lines) =>
        new(customer, Day, Day.AddDays(3), warehouse, "CUST-PO-9", null, lines.Length > 0 ? lines :
        [
            new OrderLineRequest("PAPER", "4000", "A4 paper", 10m, 80m, "VAT16"),
            new OrderLineRequest(null, "4100", "Delivery charge", 1m, 300m, "VAT16"),
        ]);

    private async Task<SalesOrderDto> ApprovedOrderAsync()
    {
        var order = await Service.CreateOrderAsync(Order(), CancellationToken.None);
        Assert.True(order.IsSuccess, order.IsFailure ? order.Error.Message : null);
        return order.Value;
    }

    private async Task<DeliveryDto> DeliverAsync(Guid orderId, params DeliveryLineRequest[] lines)
    {
        var delivery = await Service.CreateDeliveryAsync(new CreateDeliveryRequest(orderId, Day.AddDays(1), null, lines), CancellationToken.None);
        Assert.True(delivery.IsSuccess, delivery.IsFailure ? delivery.Error.Message : null);
        return delivery.Value;
    }

    private Task<Result<SalesInvoiceDto>> InvoiceAsync(Guid orderId, params InvoiceLineRequest[] lines) =>
        Service.CreateInvoiceAsync(new CreateSalesInvoiceRequest(orderId, Day.AddDays(2), lines), CancellationToken.None);

    [Fact]
    public async Task Order_checks_customer_items_warehouse_and_income_accounts()
    {
        Assert.Equal("sales.customer_not_found", (await Service.CreateOrderAsync(Order("NOBODY"), CancellationToken.None)).Error.Code);
        Assert.Equal("sales.warehouse_required", (await Service.CreateOrderAsync(Order(warehouse: null), CancellationToken.None)).Error.Code);
        Assert.Equal("sales.item_not_found", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("GHOST", "4000", "?", 1m, 1m, null)), CancellationToken.None)).Error.Code);
        Assert.Equal("sales.account_wrong_type", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest(null, "6200", "Fee", 1m, 1m, null)), CancellationToken.None)).Error.Code);
        Assert.Equal("sales.line_invalid", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("PAPER", " ", "No account", 1m, 1m, null)), CancellationToken.None)).Error.Code);

        var foreign = await Service.CreateOrderAsync(Order("USDCO"), CancellationToken.None);
        Assert.True(foreign.IsSuccess); // stock leaves at base-currency cost; the AR invoice carries the customer's currency
        Assert.Equal("USD", foreign.Value.CurrencyCode);
        Assert.Equal(1100m, foreign.Value.NetTotal);
    }

    [Fact]
    public async Task Delivery_issues_stock_to_cost_of_sales_and_invoice_books_an_ar_invoice_at_the_order_price()
    {
        var order = await ApprovedOrderAsync();

        var delivery = await DeliverAsync(order.Id, new DeliveryLineRequest(1, 6m), new DeliveryLineRequest(2, 1m));

        Assert.NotNull(delivery.PostedAt);
        Assert.Equal("SI-000001", delivery.StockDocumentNumber);
        var issue = Assert.Single(inventory.Calls);
        Assert.Equal($"sales:dn:{delivery.Id:N}", issue.SourceKey);
        Assert.Equal("5000", issue.ContraAccountCode);
        Assert.Equal([("PAPER", 6m)], issue.Lines.Select(l => (l.ItemCode, l.Quantity))); // the service line does not touch inventory

        var invoice = await InvoiceAsync(order.Id, new InvoiceLineRequest(1, 6m), new InvoiceLineRequest(2, 1m));

        Assert.True(invoice.IsSuccess, invoice.IsFailure ? invoice.Error.Message : null);
        var ar = Assert.Single(ledger.Invoices);
        Assert.Equal("SIV-000001", ar.Reference);
        Assert.Equal("sales", ar.SourceModule);
        Assert.Equal([("4000", 6m, 80m, "VAT16"), ("4100", 1m, 300m, "VAT16")], ar.Lines.Select(l => (l.IncomeAccountCode, l.Quantity, l.UnitPrice, l.TaxCode)));
        Assert.Equal("INV-000001", invoice.Value.ArInvoiceNumber);
        Assert.Equal([6m, 1m], store.Orders.Single().Lines.Select(l => l.Invoiced));
        Assert.Equal(OrderState.Open, store.Orders.Single().State);
    }

    [Fact]
    public async Task Over_delivery_and_invoicing_more_than_delivered_are_refused()
    {
        var order = await ApprovedOrderAsync();

        var tooMany = await Service.CreateDeliveryAsync(new CreateDeliveryRequest(order.Id, Day, null, [new DeliveryLineRequest(1, 11m)]), CancellationToken.None);
        Assert.Equal("sales.over_delivery", tooMany.Error.Code);

        await DeliverAsync(order.Id, new DeliveryLineRequest(1, 4m));

        Assert.Equal("sales.over_invoice", (await InvoiceAsync(order.Id, new InvoiceLineRequest(1, 5m))).Error.Code);
        Assert.Equal("sales.over_invoice", (await InvoiceAsync(order.Id, new InvoiceLineRequest(2, 1m))).Error.Code); // service not delivered yet
        Assert.Equal("sales.order_line_not_found", (await InvoiceAsync(order.Id, new InvoiceLineRequest(9, 1m))).Error.Code);
        Assert.Empty(ledger.Invoices);

        await Service.CloseOrderAsync(order.Id, CancellationToken.None); // closed early: what was delivered is still invoiced
        Assert.True((await InvoiceAsync(order.Id, new InvoiceLineRequest(1, 4m))).IsSuccess);
        Assert.Equal("sales.over_invoice", (await InvoiceAsync(order.Id, new InvoiceLineRequest(1, 1m))).Error.Code);
    }

    [Fact]
    public async Task Not_enough_stock_is_kept_and_a_retry_uses_the_same_source_key()
    {
        var order = await ApprovedOrderAsync();
        inventory.Refuse = "Only 2 of PAPER in MAIN.";

        var delivery = await DeliverAsync(order.Id, new DeliveryLineRequest(1, 3m));

        Assert.Equal("Only 2 of PAPER in MAIN.", delivery.PostingError);
        Assert.Null(delivery.PostedAt);
        Assert.Equal(0m, store.Orders.Single().Lines[0].Delivered);
        Assert.Equal("sales.posting_failed", (await Service.PostDeliveryAsync(delivery.Id, CancellationToken.None)).Error.Code);
        Assert.Equal("sales.delivery_open", (await Service.CreateDeliveryAsync(new CreateDeliveryRequest(order.Id, Day, null, [new DeliveryLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);

        inventory.Refuse = null;
        var retried = await Service.PostDeliveryAsync(delivery.Id, CancellationToken.None);

        Assert.True(retried.IsSuccess);
        Assert.NotNull(retried.Value.PostedAt);
        Assert.Single(inventory.Calls.Select(c => c.SourceKey).Distinct());
        Assert.Equal(3m, store.Orders.Single().Lines[0].Delivered);
        Assert.Equal("sales.not_postable", (await Service.PostDeliveryAsync(delivery.Id, CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task An_ar_invoice_left_by_a_lost_save_is_linked_not_booked_twice()
    {
        var order = await ApprovedOrderAsync();
        await DeliverAsync(order.Id, new DeliveryLineRequest(1, 10m), new DeliveryLineRequest(2, 1m));
        ledger.Existing = new ExistingArInvoice(Guid.CreateVersion7(), "INV-000042", 928m, false);

        var linked = await InvoiceAsync(order.Id, new InvoiceLineRequest(1, 10m));

        Assert.True(linked.IsSuccess);
        Assert.Equal("INV-000042", linked.Value.ArInvoiceNumber);
        Assert.Equal(("SHOP", "SIV-000001"), ledger.LookedUp);
        Assert.Empty(ledger.Invoices);
    }

    [Fact]
    public async Task Fully_invoiced_order_closes_and_cancel_needs_no_deliveries()
    {
        var order = await ApprovedOrderAsync();
        await DeliverAsync(order.Id, new DeliveryLineRequest(1, 10m), new DeliveryLineRequest(2, 1m));
        Assert.Equal("sales.order_has_deliveries", (await Service.CancelOrderAsync(order.Id, CancellationToken.None)).Error.Code);

        Assert.True((await InvoiceAsync(order.Id, new InvoiceLineRequest(1, 10m), new InvoiceLineRequest(2, 1m))).IsSuccess);

        Assert.Equal(OrderState.Closed, store.Orders.Single().State);
        Assert.Equal("sales.order_not_open", (await Service.CreateDeliveryAsync(new CreateDeliveryRequest(order.Id, Day, null, [new DeliveryLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);

        var other = await ApprovedOrderAsync();
        Assert.Equal(OrderState.Cancelled, (await Service.CancelOrderAsync(other.Id, CancellationToken.None)).Value.State);
    }

    [Fact]
    public async Task Pending_order_cannot_be_delivered_and_cost_of_sales_must_be_set_for_stock()
    {
        policy.Required = true;
        var pending = (await Service.CreateOrderAsync(Order(), CancellationToken.None)).Value;
        Assert.Equal("sales.order_not_open", (await Service.CreateDeliveryAsync(new CreateDeliveryRequest(pending.Id, Day, null, [new DeliveryLineRequest(1, 1m)]), CancellationToken.None)).Error.Code);

        Assert.True((await Service.ApproveOrderAsync(pending.Id, null, CancellationToken.None)).IsSuccess);
        options.CurrentValue.CostOfSalesAccountCode = "";
        policy.Required = false;

        var stock = await Service.CreateDeliveryAsync(new CreateDeliveryRequest(pending.Id, Day, null, [new DeliveryLineRequest(1, 1m)]), CancellationToken.None);
        Assert.Equal(SalesErrors.CostOfSalesAccountNotSet, stock.Error);
        Assert.Empty(inventory.Calls);

        var serviceOnly = await DeliverAsync(pending.Id, new DeliveryLineRequest(2, 1m)); // no stock, no cost of sales needed
        Assert.NotNull(serviceOnly.PostedAt);
        Assert.Null(serviceOnly.StockDocumentNumber);
    }

    [Fact]
    public async Task An_order_over_the_limit_or_for_a_late_payer_needs_someone_who_may_allow_it_and_a_reason()
    {
        // The order is 10 x 80 + 300 = 1,100, with 16% VAT 1,276.
        ledger.Credit = new CustomerCredit(3000m, 500m, 0, null);
        var first = await ApprovedOrderAsync(); // 500 + 1,276: fits
        Assert.Equal(ApprovalStatus.Approved, first.Status);
        var second = (await Service.CreateOrderAsync(Order(), CancellationToken.None)).Value; // no approval needed, but 3,052 is too much
        Assert.Equal(ApprovalStatus.Pending, second.Status);

        var credit = (await Service.CheckOrderAsync(second.Id, CancellationToken.None)).Value.Credit!;
        Assert.Equal((500m, 1276m, 1276m, 3052m, true, false), (credit.Owes, credit.OtherOrders, credit.ThisOrder, credit.WouldOwe, credit.OverLimit, credit.TooLate));

        async Task<string> Refused(ApproveSalesOrderRequest? request) => (await Service.ApproveOrderAsync(second.Id, request, CancellationToken.None)).Error.Code;
        Assert.Equal("sales.credit_stopped", await Refused(null));
        Assert.Equal("sales.credit_reason_required", await Refused(new ApproveSalesOrderRequest(" ", null, true)));
        user.MayOverride = false;
        Assert.Equal("sales.credit_not_allowed", await Refused(new ApproveSalesOrderRequest("Pays on Friday", null, true)));
        user.MayOverride = true;
        var allowed = (await Service.ApproveOrderAsync(second.Id, new ApproveSalesOrderRequest("Pays on Friday", null, true), CancellationToken.None)).Value;
        Assert.Equal((ApprovalStatus.Approved, "Would owe 3,052.00, at most 3,000.00 is allowed."), (allowed.Status, allowed.CreditException));

        // Late: 30 days are allowed, 31 are not. Today is 10 May.
        ledger.Credit = new CustomerCredit(null, 500m, 500m, new DateOnly(2027, 4, 10));
        Assert.Equal(ApprovalStatus.Approved, (await ApprovedOrderAsync()).Status);
        ledger.Credit = ledger.Credit with { OldestDueDate = new DateOnly(2027, 4, 9) };
        var late = (await Service.CreateOrderAsync(Order(), CancellationToken.None)).Value;
        Assert.Equal(ApprovalStatus.Pending, late.Status);
        Assert.Equal("The oldest unpaid invoice is 31 days late, 500.00 in all.", (await Service.CheckOrderAsync(late.Id, CancellationToken.None)).Value.Credit!.Reason);

        options.CurrentValue.CheckCredit = false;
        Assert.Null((await Service.CheckOrderAsync(late.Id, CancellationToken.None)).Value.Credit);
        Assert.True((await Service.ApproveOrderAsync(late.Id, null, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Stock_is_kept_for_the_order_approved_first()
    {
        inventory.OnHand = 12m;
        var first = await ApprovedOrderAsync(); // 10 of PAPER
        var second = await ApprovedOrderAsync();
        var stock = Assert.Single((await Service.CheckOrderAsync(second.Id, CancellationToken.None)).Value.Stock);
        Assert.Equal((10m, 12m, 10m, 2m, 8m), (stock.Needed, stock.OnHand, stock.Reserved, stock.Free, stock.Missing));
        Assert.Equal(0m, Assert.Single((await Service.CheckOrderAsync(first.Id, CancellationToken.None)).Value.Stock).Missing);

        var waits = await DeliverAsync(second.Id, new DeliveryLineRequest(1, 5m));
        Assert.Equal("PAPER: 12 in stock, but 10 is reserved for orders approved earlier.", waits.PostingError);
        Assert.Empty(inventory.Calls);

        await DeliverAsync(first.Id, new DeliveryLineRequest(1, 10m)); // the first one is served; its reservation goes with it
        Assert.NotNull((await Service.PostDeliveryAsync(waits.Id, CancellationToken.None)).Value.PostedAt);
        Assert.Equal([5m], (await new OrderReservations(store, options).ListAsync(CancellationToken.None)).Select(r => r.Quantity));

        options.CurrentValue.ReserveStock = false;
        Assert.Empty(await new OrderReservations(store, options).ListAsync(CancellationToken.None));
    }

    private sealed class FakeLedger : IReceivablesService, IChartOfAccounts, ITaxService, ITaxCodeList, IBaseCurrency
    {
        public Task<string?> GetCodeAsync(CancellationToken cancellationToken) => Task.FromResult<string?>("KES");

        public CustomerCredit Credit { get; set; } = new(null, 0, 0, null);

        public Task<CustomerCredit?> GetCreditAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult<CustomerCredit?>(Credit);

        public Task<IReadOnlyList<TaxCodeInfo>> ListUsableAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<TaxCodeInfo>>([new TaxCodeInfo("VAT16", "VAT", 16m)]);

        public List<CreateArInvoiceCommand> Invoices { get; } = [];

        public ExistingArInvoice? Existing { get; set; }

        public (string Customer, string Reference)? LookedUp { get; private set; }

        public Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken)
        {
            Invoices.Add(command);
            return Task.FromResult<Result<ArInvoiceCreated>>(new ArInvoiceCreated(Guid.CreateVersion7(), $"INV-{Invoices.Count:D6}", 0m, false));
        }

        public Task<CustomerInfo?> GetCustomerAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult(customerCode switch
        {
            "SHOP" => new CustomerInfo("SHOP", "Corner Shop", "KES", true, true),
            "USDCO" => new CustomerInfo("USDCO", "Dollar Co", "USD", false, true),
            _ => (CustomerInfo?)null,
        });

        public Task<ExistingArInvoice?> FindInvoiceAsync(string customerCode, string reference, CancellationToken cancellationToken)
        {
            LookedUp = (customerCode, reference);
            return Task.FromResult(Existing);
        }

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c[0] switch { '4' => "Income", '5' or '6' => "Expense", _ => "Asset" }, true)).ToList());

        public Task<Result<TaxCalculation>> CalculateAsync(string taxCode, decimal amount, bool inclusive, CancellationToken cancellationToken) =>
            Task.FromResult<Result<TaxCalculation>>(taxCode == "VAT16"
                ? new TaxCalculation("VAT16", 16m, amount, amount * 0.16m, amount * 1.16m, "2300", "1300")
                : Error.NotFound("ledger.tax_code_not_found", "no"));
    }

    private sealed class FakeInventory : IInventoryCatalog, IStockIssuing, IStockOnHand, IOffers, IItemSelling
    {
        public List<OfferOfDay> Offers { get; } = [];

        public Task<IReadOnlyList<OfferOfDay>> OnAsync(DateOnly day, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OfferOfDay>>(Offers);

        Task<IReadOnlyList<ItemSellingInfo>> IItemSelling.ListAsync(IReadOnlyCollection<string>? codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ItemSellingInfo>>([new ItemSellingInfo("PAPER", "OFFICE", "Office", null, null, [], [])]);

        public decimal OnHand { get; set; } = 100m;

        public Task<IReadOnlyList<StockOnHandInfo>> ListAsync(string warehouseCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockOnHandInfo>>([new StockOnHandInfo("PAPER", "A4 paper", "ream", OnHand)]);

        private readonly Dictionary<string, string> numbers = [];

        public string? Refuse { get; set; }

        public List<IssueStockCommand> Calls { get; } = [];

        public Task<IReadOnlyList<InventoryItemInfo>> GetItemsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<InventoryItemInfo>>(codes.Where(c => c == "PAPER").Select(c => new InventoryItemInfo(c, "A4 paper", "ream", true)).ToList());

        public Task<InventoryWarehouseInfo?> GetWarehouseAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult(code == "MAIN" ? new InventoryWarehouseInfo("MAIN", "Main", true) : null);

        public Task<Result<StockReceived>> IssueAsync(IssueStockCommand command, CancellationToken cancellationToken)
        {
            Calls.Add(command);
            if (!numbers.TryGetValue(command.SourceKey, out var number))
            {
                numbers[command.SourceKey] = number = $"SI-{numbers.Count + 1:D6}";
            }

            return Task.FromResult<Result<StockReceived>>(new StockReceived(Guid.Empty, number, Refuse is null, Refuse));
        }
    }

    private sealed class Store : ISalesRepository, ISalesUnitOfWork
    {
        private readonly Dictionary<string, long> counters = [];

        public List<SalesOrder> Orders { get; } = [];

        public List<Delivery> Deliveries { get; } = [];

        public List<SalesInvoice> Invoices { get; } = [];

        public Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(string? customerCode, OrderState? state, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SalesOrder>>(Orders);

        public Task<SalesOrder?> GetOrderAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Orders.SingleOrDefault(o => o.Id == id));

        public void Add(SalesOrder order) => Orders.Add(order);

        public Task<IReadOnlyList<SalesOrder>> ListUnbilledOrdersAsync(string customerCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SalesOrder>>(Orders.Where(o => o.CustomerCode == customerCode && o.IsOpen).ToList());

        public Task<IReadOnlyList<PromisedStock>> ListPromisedAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PromisedStock>>(Orders.Where(o => o.IsOpen).SelectMany(o => o.Lines.Where(l => l.IsStock && l.ToDeliver > 0)
                .Select(l => new PromisedStock(o.Id, o.Number, o.VerifiedAt!.Value, l.ItemCode!, o.WarehouseCode!, l.ToDeliver))).ToList());

        public Task LockAsync(string name, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<Delivery>> ListDeliveriesAsync(Guid? orderId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Delivery>>(Deliveries);

        public Task<Delivery?> GetDeliveryAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Deliveries.SingleOrDefault(d => d.Id == id));

        public Task<bool> AnyOpenDeliveryAsync(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(Deliveries.Any(d => d.OrderId == orderId && d.IsOpen));

        public void Add(Delivery delivery) => Deliveries.Add(delivery);

        public Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SalesInvoice>>(Invoices);

        public Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Invoices.SingleOrDefault(i => i.Id == id));

        public void Add(SalesInvoice invoice) => Invoices.Add(invoice);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var saved = new Dictionary<string, long>(counters); // a failed transaction rolls back the counter and new rows
            var (orders, deliveries, invoices) = (Orders.Count, Deliveries.Count, Invoices.Count);
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                Orders.RemoveRange(orders, Orders.Count - orders);
                Deliveries.RemoveRange(deliveries, Deliveries.Count - deliveries);
                Invoices.RemoveRange(invoices, Invoices.Count - invoices);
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
        public bool MayOverride { get; set; } = true;

        public string? UserName => name;

        public bool HasPermission(string permission) => MayOverride || permission != "sales.credit.override";
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 5, 10, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<SalesOptions>
    {
        public SalesOptions CurrentValue { get; } = new() { CostOfSalesAccountCode = "5000" };

        public SalesOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<SalesOptions, string?> listener) => null;
    }
}
