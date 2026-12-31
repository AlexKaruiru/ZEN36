using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Application.Services;
using Zen36.Modules.Sales.Application.Validators;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Sales;

/// <summary>Price lists, customer terms, discounts and quotes.</summary>
public sealed partial class SellingTests
{
    private static readonly DateOnly Today = new(2027, 5, 10); // the clock

    private static CancellationToken None => CancellationToken.None;

    private QuoteService Quoting => new(
        quotes, Pricing, Checks, Offers, ledger, ledger, new Rates(), store, new User("checker"), new Clock(), policy, options, new CreateSalesQuoteRequestValidator());

    private static CreateSalesQuoteRequest Quote(string? customer = "SHOP", string? name = null, string? currency = null, decimal discount = 10m) => new(
        customer, name, currency, Today, Today.AddDays(14), null, null,
        [new OrderLineRequest("PAPER", "4000", "A4 paper", 10m, 80m, "VAT16", discount), new OrderLineRequest(null, "4100", "Delivery", 1m, 300m, null)]);

    private async Task PricesAsync(string code, bool isDefault, params (decimal From, DateOnly Day, decimal Price)[] set)
    {
        Assert.True((await Pricing.CreateAsync(new CreatePriceListRequest(code, code, "KES", isDefault), None)).IsSuccess);
        if (set.Length > 0)
        {
            Assert.True((await Pricing.SetPricesAsync(code, new SetPricesRequest(set.Select(p => new PriceRequest("paper", p.From, p.Day, p.Price)).ToList()), None)).IsSuccess);
        }
    }

    private async Task<decimal?> AgreedAsync(decimal quantity, DateOnly day, string? customer = "SHOP") => (await Pricing.ForAsync(customer, "KES", day, None)).Agreed("PAPER", quantity);

    [Fact]
    public async Task The_price_depends_on_the_day_the_quantity_and_the_customer()
    {
        await PricesAsync("RETAIL", true, (0, Day, 100m), (50, Day, 90m), (0, Day.AddDays(7), 110m));

        Assert.Null(await AgreedAsync(1, Day.AddDays(-1)));
        Assert.Equal(100m, await AgreedAsync(49, Day));
        Assert.Equal(90m, await AgreedAsync(50, Day));
        Assert.Equal(110m, await AgreedAsync(1, Day.AddDays(7)));
        Assert.Equal(90m, await AgreedAsync(50, Day.AddDays(7))); // that step did not change

        await PricesAsync("TRADE", false, (0, Day, 95m));
        Assert.True((await Pricing.SetTermsAsync("SHOP", new SetCustomerTermsRequest("trade", 2.5m), None)).IsSuccess);
        Assert.Equal(92.625m, await AgreedAsync(60, Day)); // their own list prices the item for all quantities, and 2.5% comes off
        Assert.Equal(90m, await AgreedAsync(60, Day, null));

        await Pricing.UpdateAsync("TRADE", new UpdatePriceListRequest("Trade", false, false), None);
        Assert.Equal(87.75m, await AgreedAsync(60, Day)); // switched off: the default one again, still with the discount

        Assert.True((await Pricing.SetTermsAsync("SHOP", new SetCustomerTermsRequest(null, 0), None)).IsSuccess);
        Assert.Empty(prices.Terms);
    }

    [Fact]
    public async Task Price_lists_refuse_what_makes_no_sense()
    {
        await PricesAsync("RETAIL", true, (0, Day, 100m));
        await PricesAsync("NEW", true);
        Assert.Equal(["NEW"], prices.Lists.Where(l => l.IsDefault).Select(l => l.Code)); // one default at a time

        Assert.Equal("sales.price_list_exists", (await Pricing.CreateAsync(new CreatePriceListRequest("new", "Again", "KES", false), None)).Error.Code);
        Assert.Equal("sales.price_list_invalid", (await Pricing.CreateAsync(new CreatePriceListRequest("A B", "Bad", "KES", false), None)).Error.Code);
        Assert.Equal("sales.item_not_found", (await Pricing.SetPricesAsync("NEW", new SetPricesRequest([new PriceRequest("GHOST", 0, Day, 1)]), None)).Error.Code);
        Assert.Equal("sales.price_invalid", (await Pricing.SetPricesAsync("NEW", new SetPricesRequest([new PriceRequest("PAPER", 0, Day, -1)]), None)).Error.Code);
        Assert.Equal("sales.prices_required", (await Pricing.SetPricesAsync("NEW", new SetPricesRequest([]), None)).Error.Code);
        Assert.Equal("sales.price_list_currency", (await Pricing.SetTermsAsync("USDCO", new SetCustomerTermsRequest("NEW", 0), None)).Error.Code);
        Assert.Equal("sales.discount_invalid", (await Pricing.SetTermsAsync("SHOP", new SetCustomerTermsRequest(null, 100.01m), None)).Error.Code);

        var same = await Pricing.SetPricesAsync("RETAIL", new SetPricesRequest([new PriceRequest("PAPER", 0, Day, 105m)]), None);
        Assert.Equal(105m, Assert.Single(same.Value.Prices).UnitPrice); // the same day again corrects it
        Assert.Empty((await Pricing.RemovePriceAsync("RETAIL", same.Value.Prices[0].Id, None)).Value.Prices);
    }

    [Fact]
    public async Task A_discount_lowers_the_unit_price_up_to_the_invoice()
    {
        await PricesAsync("RETAIL", true, (0, Day, 85m));
        var order = await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("PAPER", "4000", "A4 paper", 3m, 80m, "VAT16", 12.5m)), None);

        var line = Assert.Single(order.Value.Lines);
        Assert.Equal((80m, 12.5m, 70m, 85m, 210m), (line.BasePrice, line.DiscountPercent, line.UnitPrice, line.AgreedPrice, line.Net));
        await DeliverAsync(order.Value.Id, new DeliveryLineRequest(1, 3m));
        Assert.True((await InvoiceAsync(order.Value.Id, new InvoiceLineRequest(1, 3m))).IsSuccess);
        Assert.Equal(70m, Assert.Single(ledger.Invoices).Lines[0].UnitPrice);

        Assert.Equal("sales.discount_invalid", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("PAPER", "4000", "A4", 1m, 1m, null, 101m)), None)).Error.Code);
        Assert.Equal("sales.discount_invalid", (await Service.CreateOrderAsync(Order(lines: new OrderLineRequest("PAPER", "4000", "A4", 1m, 1m, null, -1m)), None)).Error.Code);
    }

    [Fact]
    public async Task A_quote_becomes_one_order_and_opens_again_when_that_is_cancelled()
    {
        var quote = (await Quoting.CreateAsync(Quote(), None)).Value;
        Assert.Equal(("QUO-000001", 1020m, 115.2m), (quote.Number, quote.NetTotal, quote.TaxTotal));

        var order = await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None);
        Assert.Equal("QUO-000001", order.Value.QuoteNumber);
        var made = (await Quoting.GetAsync(quote.Id, None)).Value;
        Assert.Equal((QuoteOutcome.Ordered, order.Value.Number), (made.Outcome, made.OrderNumber));
        Assert.Equal("sales.quote_not_open", (await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None)).Error.Code);

        Assert.True((await Service.CancelOrderAsync(order.Value.Id, None)).IsSuccess);
        Assert.Equal((QuoteOutcome.Open, null), (quotes.All[0].Outcome, quotes.All[0].OrderId));
        Assert.Equal("sales.quote_for_other", (await Service.CreateOrderAsync(Order("USDCO") with { QuoteId = quote.Id }, None)).Error.Code);

        Assert.Equal("sales.decline_reason_required", (await Quoting.DeclineAsync(quote.Id, new DeclineQuoteRequest(" "), None)).Error.Code);
        Assert.True((await Quoting.DeclineAsync(quote.Id, new DeclineQuoteRequest("Too dear"), None)).IsSuccess);
        Assert.Equal("sales.quote_not_open", (await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None)).Error.Code);
    }

    [Fact]
    public async Task An_offer_lowers_the_usual_price_and_a_quote_keeps_it()
    {
        await PricesAsync("RETAIL", true, (0, Day, 43.103448m)); // 50 with tax
        static OfferOfDay Of(string code, string[] groups, TimeOnly? from = null) => new(new OfferRule(code, $"Three for 100 {code}", OfferKind.SetPrice, 100m, 3, null, [], groups), from, null);
        inventory.Offers.AddRange([Of("OFF-1", ["OFFICE"]), Of("OFF-2", ["NOTHING"]), Of("OFF-3", [], new TimeOnly(17, 0))]);
        Assert.Equal(["PAPER"], Assert.Single((await Pricing.ProposeAsync("SHOP", null, Day, None)).Value.Offers).Items);
        Assert.Empty((await Pricing.ProposeAsync("USDCO", null, Day, None)).Value.Offers); // offers are in shillings

        static OrderLineRequest Line(decimal quantity, decimal price) => new("PAPER", "4000", "A4 paper", quantity, price, "VAT16");
        var quote = (await Quoting.CreateAsync(Quote() with { Lines = [Line(3m, 43.103448m), Line(3m, 40m)], WithOffers = true }, None)).Value;
        Assert.Equal((28.735632m, "OFF-1", 86.21m), (quote.Lines[0].UnitPrice, quote.Lines[0].OfferCode, quote.Lines[0].Net)); // 100 with tax
        Assert.Equal((40m, null), (quote.Lines[1].UnitPrice, quote.Lines[1].OfferCode)); // a price of its own
        Assert.Null((await Quoting.CreateAsync(Quote() with { Lines = [Line(3m, 43.103448m)] }, None)).Value.Lines[0].OfferCode); // not asked for

        inventory.Offers.Clear();
        var order = (await Service.CreateOrderAsync(Order(lines: [Line(3m, 43.103448m), Line(2m, 43.103448m)]) with { QuoteId = quote.Id, WithOffers = true }, None)).Value;
        Assert.Equal((28.735632m, "Three for 100 OFF-1"), (order.Lines[0].UnitPrice, order.Lines[0].OfferName));
        Assert.Equal((43.103448m, null), (order.Lines[1].UnitPrice, order.Lines[1].OfferCode)); // another quantity than quoted
    }

    [Fact]
    public async Task A_quote_past_its_last_day_is_extended_first()
    {
        var quote = (await Quoting.CreateAsync(Quote() with { QuoteDate = Day, ValidUntil = Today.AddDays(-1) }, None)).Value;
        Assert.Equal("sales.quote_expired", (await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None)).Error.Code);
        Assert.Equal("sales.valid_until_invalid", (await Quoting.ExtendAsync(quote.Id, new ExtendQuoteRequest(Today.AddDays(-1)), None)).Error.Code);
        Assert.True((await Quoting.ExtendAsync(quote.Id, new ExtendQuoteRequest(Today), None)).IsSuccess);
        Assert.Equal([quote.Number], (await new QuoteReminders(quotes).DueAsync(Today, None)).Select(r => r.Number));
        Assert.True((await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None)).IsSuccess);
        Assert.Empty(await new QuoteReminders(quotes).DueAsync(Today, None));
    }

    [Fact]
    public async Task Somebody_who_is_not_a_customer_yet_gets_a_quote_too()
    {
        Assert.Equal("sales.quote_needs_name", (await Quoting.CreateAsync(Quote(null, " ", "KES"), None)).Error.Code);
        Assert.Equal("sales.quote_needs_name", (await Quoting.CreateAsync(Quote(null, "New Cafe"), None)).Error.Code);
        Assert.Equal("ledger.no_rate", (await Quoting.CreateAsync(Quote(null, "New Cafe", "XXX"), None)).Error.Code);

        var quote = (await Quoting.CreateAsync(Quote(null, "New Cafe", "kes"), None)).Value;
        Assert.Equal((null, "New Cafe", "KES"), (quote.CustomerCode, quote.CustomerName, quote.CurrencyCode));
        Assert.True((await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None)).IsSuccess); // made a customer meanwhile
    }

    [Fact]
    public async Task A_waiting_quote_is_corrected_and_not_ordered()
    {
        policy.Required = true;
        var quote = (await Quoting.CreateAsync(Quote(), None)).Value;
        Assert.Equal(ApprovalStatus.Pending, quote.Status);
        Assert.Equal("sales.quote_not_open", (await Service.CreateOrderAsync(Order() with { QuoteId = quote.Id }, None)).Error.Code);

        var corrected = (await Quoting.CorrectAsync(quote.Id, Quote(discount: 0), None)).Value;
        Assert.Equal((quote.Number, 1100m, 128m), (corrected.Number, corrected.NetTotal, corrected.TaxTotal));
        policy.Required = false;
        await Quoting.CorrectAsync(quote.Id, Quote(), None);
        Assert.Equal("audit.wrong_status", (await Quoting.CorrectAsync(quote.Id, Quote(), None)).Error.Code);
    }

    private sealed class Quotes : IQuoteRepository
    {
        public List<SalesQuote> All { get; } = [];

        public Task<IReadOnlyList<SalesQuote>> ListAsync(QuoteOutcome? outcome, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SalesQuote>>(All);

        public Task<IReadOnlyList<SalesQuote>> ListEndingAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SalesQuote>>(All.Where(q => q.Outcome == QuoteOutcome.Open && q.ValidUntil >= from && q.ValidUntil <= to).ToList());

        public Task<SalesQuote?> GetAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(All.SingleOrDefault(q => q.Id == id));

        public void Add(SalesQuote quote) => All.Add(quote);
    }

    private sealed class Prices : IPriceRepository
    {
        public List<PriceList> Lists { get; } = [];

        public List<CustomerTerms> Terms { get; } = [];

        public Task<IReadOnlyList<PriceList>> ListAsync(bool track, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PriceList>>(Lists);

        public Task<PriceList?> GetAsync(string code, bool track, CancellationToken cancellationToken) => Task.FromResult(Lists.SingleOrDefault(l => l.Code == code));

        public Task<PriceList?> GetAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Lists.SingleOrDefault(l => l.Id == id));

        public void Add(PriceList list) => Lists.Add(list);

        public Task<IReadOnlyList<CustomerTerms>> ListTermsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CustomerTerms>>(Terms);

        public Task<CustomerTerms?> GetTermsAsync(string customerCode, bool track, CancellationToken cancellationToken) =>
            Task.FromResult(Terms.SingleOrDefault(t => t.CustomerCode == customerCode));

        public void Add(CustomerTerms terms) => Terms.Add(terms);

        public void Remove(CustomerTerms terms) => Terms.Remove(terms);
    }

    private sealed class Rates : IExchangeRateService
    {
        public Task<Result<CurrencyConversion>> ConvertToBaseAsync(string currencyCode, decimal amount, DateOnly date, CancellationToken cancellationToken) =>
            Task.FromResult<Result<CurrencyConversion>>(currencyCode == "XXX" ? Error.Rule("ledger.no_rate", "No rate.") : new CurrencyConversion(currencyCode, amount, "KES", 1m, date, amount));
    }
}
