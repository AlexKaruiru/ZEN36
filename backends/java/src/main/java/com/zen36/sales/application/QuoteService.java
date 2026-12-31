package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.sales.application.SalesDtos.*;
import com.zen36.sales.domain.QuoteOutcome;
import com.zen36.sales.domain.SalesErrors;
import com.zen36.sales.domain.SalesQuote.Party;
import com.zen36.sales.domain.SalesQuote;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Quotes up to the customer's answer; the order made from one is entered through {@link SellingService}. */
// Not yet: versions of a quote (copy it), alternatives in one quote, acceptance by the customer on-line, quotes from a CRM opportunity.
@Service
@Transactional
public class QuoteService implements Reminders {

    private static final int DAYS_BEFORE = 3;

    private final Store store;
    private final DocumentNumbers numbers;
    private final PriceService prices;
    private final SaleLineChecks checks;
    private final SaleOffers offers;
    private final Receivables receivables;
    private final TaxCalculator taxes;
    private final ExchangeRates rates;
    private final ApprovalPolicy approvals;
    private final Live<SalesOptions> options;

    QuoteService(Store store, DocumentNumbers numbers, PriceService prices, SaleLineChecks checks, SaleOffers offers, Receivables receivables, TaxCalculator taxes, ExchangeRates rates,
                 ApprovalPolicy approvals, Live<SalesOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.prices = prices;
        this.checks = checks;
        this.offers = offers;
        this.receivables = receivables;
        this.taxes = taxes;
        this.rates = rates;
        this.approvals = approvals;
        this.options = options;
    }

    /** outcome null = all. */
    @Transactional(readOnly = true)
    public List<SalesQuoteDto> list(QuoteOutcome outcome) {
        return store.top(SalesQuote.class, SellingService.LIST_LIMIT, "select q from SalesQuote q where ?1 is null or q.outcome = ?1 order by q.number desc", outcome).stream()
            .map(SalesQuoteDto::of).toList();
    }

    @Transactional(readOnly = true)
    public SalesQuoteDto get(UUID id) { return SalesQuoteDto.of(found(store.find(SalesQuote.class, id), id)); }

    public SalesQuoteDto create(CreateSalesQuoteRequest r) { return SalesQuoteDto.of(save(null, r)); }

    /** While it waits for approval, with the same checks as a new one. */
    public SalesQuoteDto correct(UUID id, CreateSalesQuoteRequest r) { return SalesQuoteDto.of(save(id, r)); }

    private SalesQuote save(UUID correctId, CreateSalesQuoteRequest r) {
        var to = party(r);
        checks.check(r.lines());
        var lines = SaleLineChecks.inputs(r.lines(), prices.pricesFor(to.customerCode(), to.currencyCode(), r.quoteDate()));
        if (Boolean.TRUE.equals(r.withOffers())) {
            lines = offers.takeOff(lines, to.currencyCode(), r.quoteDate());
        }
        var existing = correctId == null ? null : found(store.lock(SalesQuote.class, correctId), correctId);
        var created = SalesQuote.create(existing != null ? existing.getNumber() : numbers.next("sales", "QUO", "QUO"), to, r.quoteDate(), r.validUntil(), r.reference(), r.notes(),
            lines, options.get().amountDecimals());
        created.setTax(l -> l.getTaxCode() == null ? BigDecimal.ZERO : taxes.calculate(l.getTaxCode(), l.getNet(), false).tax());
        var quote = existing != null ? existing : created;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush(); // before it can be approved by policy: lines change only while it waits
        }
        approvals.apply(quote, SalesQuote.RECORD_TYPE);
        if (existing == null) {
            store.add(quote);
        }
        store.flush();
        return quote;
    }

    /** A customer we have, or a name and a currency we know a rate of. */
    private Party party(CreateSalesQuoteRequest r) {
        if (clean(r.customerCode()) != null) {
            var customer = SellingService.customer(receivables, r.customerCode());
            return new Party(customer.code(), customer.name(), customer.currencyCode());
        }
        var currency = code(r.currencyCode());
        if (currency.length() != 3) {
            throw SalesErrors.QUOTE_NEEDS_NAME.toException();
        }
        rates.toBase(currency, BigDecimal.ONE, r.quoteDate());
        return new Party(null, r.customerName(), currency);
    }

    public SalesQuoteDto approve(UUID id, ApprovalDecisionRequest decision) { return change(id, q -> ApprovalDecisionRequest.approve(q, decision)); }

    public SalesQuoteDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, q -> ApprovalDecisionRequest.reject(q, decision)); }

    public SalesQuoteDto decline(UUID id, DeclineQuoteRequest r) { return change(id, q -> q.decline(r.reason())); }

    public SalesQuoteDto extend(UUID id, ExtendQuoteRequest r) { return change(id, q -> q.extend(r.validUntil(), BusinessTime.today())); }

    private SalesQuoteDto change(UUID id, Consumer<SalesQuote> work) {
        var quote = found(store.lock(SalesQuote.class, id), id);
        work.accept(quote);
        store.flush();
        return SalesQuoteDto.of(quote);
    }

    static SalesQuote found(SalesQuote quote, UUID id) {
        if (quote == null) {
            throw SalesErrors.quoteNotFound(id).toException();
        }
        return quote;
    }

    /** Quotes without an answer that end in a few days, for whoever made them. */
    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        return store.list(SalesQuote.class, "select q from SalesQuote q where q.status = ?1 and q.outcome = ?2 and q.validUntil between ?3 and ?4", ApprovalStatus.Approved, QuoteOutcome.Open, today,
                today.plusDays(DAYS_BEFORE)).stream()
            .map(q -> new Reminder("sales.quote", q.getId() + " " + q.getValidUntil().format(DateTimeFormatter.BASIC_ISO_DATE), q.getNumber(), q.getCustomerName(), q.getValidUntil(),
                "/sales/quotes/" + q.getId(), "sales.orders.edit", q.getCreatedBy())).toList();
    }
}
