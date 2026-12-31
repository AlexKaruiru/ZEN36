package com.zen36.pos.application;

import static com.zen36.pos.application.PosDtos.sum;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.InventoryCatalog.ItemInfo;
import com.zen36.inventory.contracts.InventoryCatalog.PackInfo;
import com.zen36.inventory.contracts.InventoryCatalog.SellingInfo;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.OfferEngine;
import com.zen36.inventory.contracts.Offers.OfferLine;
import com.zen36.inventory.contracts.Offers.OfferOfDay;
import com.zen36.inventory.contracts.Offers;
import com.zen36.inventory.contracts.StockMovements.*;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.pos.application.PosDtos.*;
import com.zen36.pos.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.Duration;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.TreeMap;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Shifts with cash-up, and receipts. Each sale splits its tax per line when sold; nothing reaches the ledger per receipt. A closed shift posts one
 * journal (drawer cash, other payment accounts, revenue, output tax, cash over or short) and issues its stock once, both under the shift's own key, so
 * a refusal can be tried again.
 */
// Not yet: refunds/returns after cash-up, price lists, customers on account (AR), cash drops/pay-outs, receipt printing templates, loyalty,
// device registration for offline tills.
@Service
@Transactional
public class ShiftService {

    private static final String SOURCE_MODULE = "pos";
    private static final int LIST_LIMIT = 500;
    private static final Duration CLOCK_SKEW = Duration.ofMinutes(5);
    /** With it a user sees, sells on and closes every shift; without it only the shifts opened in their own name. */
    private static final String ALL_SHIFTS = "pos.shifts.view_all";
    /** With it a user may sell an item that has a fixed price at another price or tax. */
    private static final String CHANGE_PRICES = "pos.prices.change";

    private final Store store;
    private final DocumentNumbers numbers;
    private final PostingService posting;
    private final TaxCalculator taxes;
    private final InventoryCatalog catalog;
    private final Offers offers;
    private final StockMovements stock;
    private final OwnTransaction ownTransaction;
    private final Live<PosOptions> options;

    ShiftService(Store store, DocumentNumbers numbers, PostingService posting, TaxCalculator taxes, InventoryCatalog catalog, Offers offers, StockMovements stock, OwnTransaction ownTransaction,
                 Live<PosOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.posting = posting;
        this.taxes = taxes;
        this.catalog = catalog;
        this.offers = offers;
        this.stock = stock;
        this.ownTransaction = ownTransaction;
        this.options = options;
    }

    // ---- Shifts

    /** tillCode null = all. */
    @Transactional(readOnly = true)
    public List<ShiftDto> list(String tillCode, boolean openOnly) {
        var shifts = store.top(Shift.class, LIST_LIMIT, "select s from Shift s where (?1 = '' or s.tillCode = ?1) and (?2 = false or s.status = ?3) and (?4 = true or lower(s.cashier) = ?5)"
            + " order by s.number desc", code(tillCode), openOnly, ShiftStatus.Open, seesAll(), CurrentUser.userName().toLowerCase(Locale.ROOT));
        var sales = store.list(PosSale.class, "select s from PosSale s where s.shiftId in ?1", shifts.stream().map(Shift::getId).toList()).stream()
            .collect(Collectors.groupingBy(PosSale::getShiftId));
        return shifts.stream().map(s -> ShiftDto.of(s, sales.getOrDefault(s.getId(), List.of()), countsBlind(s))).toList();
    }

    @Transactional(readOnly = true)
    public ShiftDto get(UUID id) {
        var shift = usable(store.find(Shift.class, id), id);
        return ShiftDto.of(shift, salesOf(shift), countsBlind(shift));
    }

    public ShiftDto open(OpenShiftRequest r) {
        var code = code(r.tillCode());
        var till = store.byCode(Till.class, code);
        if (till == null || !till.isActive()) {
            throw PosErrors.tillNotFound(code).toException();
        }
        if (!seesAll() && !CurrentUser.userName().equalsIgnoreCase(clean(r.cashier()))) {
            throw PosErrors.CASHIER_NOT_YOU.toException();
        }
        store.lock(Till.class, till.getId());
        if (TillSetupService.openShift(store, till) != null) {
            throw PosErrors.shiftOpenOnTill(till.getCode()).toException();
        }
        var shift = Shift.open(numbers.next("pos", "SHIFT", "SHIFT"), till, r.cashier(), r.openingFloat());
        store.add(shift);
        store.flushOr(PosErrors.shiftOpenOnTill(till.getCode()));
        return ShiftDto.of(shift, List.of());
    }

    /** Ends selling, so that the next cashier can open the till; the drawer is counted later. */
    public ShiftDto endSelling(UUID id) {
        var shift = usable(store.lock(Shift.class, id), id);
        shift.endSelling();
        store.flush();
        return ShiftDto.of(shift, salesOf(shift), countsBlind(shift));
    }

    /** Cash-up: what was counted against what is expected. {@link #post} comes after it, once this is saved: a refusal there leaves the shift closed. */
    public void close(UUID id, CloseShiftRequest r) {
        var shift = usable(store.lock(Shift.class, id), id);
        shift.close(r.countedCash(), sum(salesOf(shift).stream().filter(PosSale::isCompleted).map(PosSale::cashTaken)), r.note());
        store.flush();
    }

    /** One journal and one stock issue at cost for a closed shift; again after a refusal, never twice. */
    public ShiftDto post(UUID id) {
        var shift = found(store.lock(Shift.class, id), id);
        if (!shift.isClosed()) {
            throw PosErrors.shiftNotClosed(shift.getNumber()).toException();
        }
        var sales = salesOf(shift);
        if (!shift.isPosted()) {
            var done = sales.stream().filter(PosSale::isCompleted).toList();
            var till = store.find(Till.class, shift.getTillId());
            var date = BusinessTime.dayOf(shift.getEndedAt() == null ? shift.getClosedAt() : shift.getEndedAt());
            var errors = new ArrayList<String>();
            if (shift.getJournalNumber() == null) {
                postJournal(shift, till, done, date, errors);
            }
            if (shift.getStockIssueNumber() == null) {
                issueStock(shift, till, done, date, errors);
            }
            shift.endPosting(errors);
            store.flush();
        }
        return ShiftDto.of(shift, sales);
    }

    private void postJournal(Shift shift, Till till, List<PosSale> sales, LocalDate date, List<String> errors) {
        var missing = new ArrayList<String>();
        var lines = journalLines(shift, till, sales, missing);
        errors.addAll(missing);
        if (!missing.isEmpty() || lines.isEmpty()) {
            return;
        }
        var command = new PostJournalCommand(date, shift.getNumber(), "POS shift " + shift.getNumber() + " till " + shift.getTillCode(), lines, SOURCE_MODULE, shift.sourceKey());
        try {
            shift.journalPosted(ownTransaction.run(() -> posting.post(command)).number());
        } catch (DomainException refused) {
            errors.add("Ledger: " + refused.error().message());
        }
    }

    private void issueStock(Shift shift, Till till, List<PosSale> sales, LocalDate date, List<String> errors) {
        var items = new TreeMap<String, BigDecimal>();
        sales.stream().flatMap(s -> s.getLines().stream()).forEach(l -> items.merge(l.getItemCode(), l.units(), BigDecimal::add));
        if (items.isEmpty()) {
            return;
        }
        var costOfSales = clean(options.get().costOfSalesAccountCode());
        if (costOfSales == null) {
            errors.add("Set Pos:CostOfSalesAccountCode.");
            return;
        }
        var command = new IssueStock(new Source(shift.sourceKey(), SOURCE_MODULE, CurrentUser.userName(), shift.getNumber()), date, till.getWarehouseCode(), costOfSales,
            items.entrySet().stream().map(i -> new IssueLine(i.getKey(), i.getValue())).toList(), null);
        try {
            shift.stockIssued(ownTransaction.run(() -> stock.issue(command)).numberOrRefusal());
        } catch (DomainException refused) {
            errors.add("Stock: " + refused.error().message());
        }
    }

    /**
     * Dr drawer cash (counted less the float), Dr each other payment account, Cr revenue (net), Cr output tax per account, Cr/Dr cash over or short. It
     * balances because paid less change = gross.
     */
    private List<PostingLine> journalLines(Shift shift, Till till, List<PosSale> sales, List<String> missing) {
        var o = options.get();
        var amounts = new TreeMap<String, BigDecimal>(); // + debit, - credit
        add(amounts, till.getCashAccountCode(), shift.getCountedCash().subtract(shift.getOpeningFloat()), "Till has no cash account.", missing);
        sales.stream().flatMap(s -> s.getPayments().stream()).filter(p -> p.getKind() != PaymentKind.Cash)
            .forEach(p -> add(amounts, p.getAccountCode(), p.getAmount(), "Payment method " + p.getMethodCode() + " has no account.", missing));
        var lines = sales.stream().flatMap(s -> s.getLines().stream()).toList();
        add(amounts, o.revenueAccountCode(), sum(lines.stream().map(PosSaleLine::getNet)).negate(), "Set Pos:RevenueAccountCode.", missing);
        lines.forEach(l -> add(amounts, l.getOutputTaxAccountCode(), l.getTax().negate(), "Tax code " + l.getTaxCode() + " has no output tax account.", missing));
        CashMovementService.of(store, shift.getId()).stream().filter(m -> !m.isVoided())
            .forEach(m -> add(amounts, m.getAccountCode(), m.getDirection() == CashDirection.Out ? m.getAmount() : m.getAmount().negate(), "Cash reason " + m.getReasonCode() + " has no account.", missing));
        add(amounts, o.cashOverShortAccountCode(), shift.getVariance().negate(), "Set Pos:CashOverShortAccountCode.", missing);
        return amounts.entrySet().stream().filter(a -> a.getValue().signum() != 0)
            .map(a -> new PostingLine(a.getKey(), a.getValue().max(BigDecimal.ZERO), a.getValue().negate().max(BigDecimal.ZERO), "POS " + shift.getNumber())).toList();
    }

    private static void add(Map<String, BigDecimal> amounts, String account, BigDecimal amount, String problem, List<String> missing) {
        if (amount.signum() == 0) {
            return;
        }
        if (clean(account) != null) {
            amounts.merge(account.trim(), amount, BigDecimal::add);
        } else if (!missing.contains(problem)) {
            missing.add(problem);
        }
    }

    // ---- Sales

    @Transactional(readOnly = true)
    public List<SaleDto> sales(UUID shiftId) { return salesOf(usable(store.find(Shift.class, shiftId), shiftId)).stream().map(SaleDto::of).toList(); }

    @Transactional(readOnly = true)
    public SaleDto sale(UUID id) {
        var sale = foundSale(id);
        usable(store.find(Shift.class, sale.getShiftId()), sale.getShiftId());
        return SaleDto.of(sale);
    }

    /** isNew: false when the till had synced it before; then this is the first one. */
    public record Sold(SaleDto sale, boolean isNew) { }

    public Sold sell(CreateSaleRequest r) {
        var reference = clean(r.clientReference());
        if (reference != null) {
            numbers.lock("pos.sale " + reference); // the same sale sent twice at once: the second waits here and finds the first
            var synced = store.first(PosSale.class, "select s from PosSale s where s.clientReference = ?1", reference);
            if (synced != null) {
                return new Sold(SaleDto.of(synced), false);
            }
        }
        var shift = usable(store.lock(Shift.class, r.shiftId()), r.shiftId());
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var soldAt = r.soldAt() == null ? now : r.soldAt();
        if (shift.isOpen() && (soldAt.isBefore(shift.getOpenedAt()) || soldAt.isAfter(now.plus(CLOCK_SKEW)))) {
            throw PosErrors.saleTimeInvalid(shift.getNumber()).toException();
        }
        var lines = lines(r.lines() == null ? List.of() : r.lines(), soldAt);
        var payments = (r.payments() == null ? List.<SalePaymentRequest>of() : r.payments()).stream().map(this::payment).toList();
        var sale = PosSale.create(numbers.next("pos", "RCPT", "RCPT"), shift, reference, soldAt, r.customerName(), lines, payments);
        store.add(sale);
        store.flush();
        return new Sold(SaleDto.of(sale), true);
    }

    private List<PosSaleLine> lines(List<SaleLineRequest> requests, OffsetDateTime soldAt) {
        var codes = requests.stream().map(l -> code(l.itemCode())).distinct().toList();
        var active = catalog.items(codes).stream().filter(ItemInfo::isActive).map(ItemInfo::code).collect(Collectors.toSet());
        var missing = codes.stream().filter(c -> !active.contains(c)).toList();
        if (!missing.isEmpty()) {
            throw PosErrors.itemsNotFound(missing).toException();
        }
        var lines = new ArrayList<PosSaleLine>();
        var selling = catalog.selling(codes).stream().collect(Collectors.toMap(SellingInfo::itemCode, s -> s));
        for (var r : requests) {
            var item = selling.get(code(r.itemCode()));
            var pack = pack(item, clean(r.pack()));
            var price = pack == null ? item.price() : pack.price();
            var changed = price != null && (price.compareTo(r.unitPrice()) != 0 || !code(r.taxCode()).equals(code(item.taxCode())));
            if (changed && !CurrentUser.get().has(CHANGE_PRICES)) {
                throw PosErrors.priceFixed(item.itemCode(), price).toException();
            }
            lines.add(new PosSaleLine(lines.size() + 1, r.itemCode(), r.description(), r.quantity(), r.unitPrice(), pack == null ? null : pack.name(),
                pack == null ? BigDecimal.ONE : pack.quantity(), changed ? price : null));
        }
        applyOffers(lines, selling, soldAt);
        for (var line : lines) {
            var taxCode = clean(requests.get(line.getLineNo() - 1).taxCode());
            if (taxCode != null && line.getGross().signum() > 0) {
                line.applyTax(taxes.calculate(taxCode, line.getGross(), true));
            }
        }
        return lines;
    }

    /** The offers of the moment it was sold, also when the till sends it later. A price the cashier changed is the last word: no offer on top. */
    private void applyOffers(List<PosSaleLine> lines, Map<String, SellingInfo> selling, OffsetDateTime soldAt) {
        var time = BusinessTime.local(soldAt).toLocalTime();
        var running = offers.on(BusinessTime.dayOf(soldAt)).stream().filter(o -> o.runsAt(time)).map(OfferOfDay::rule).toList();
        var open = lines.stream().filter(l -> l.getListPrice() == null).toList();
        var applied = OfferEngine.apply(running, open.stream()
            .map(l -> new OfferLine(l.getItemCode(), selling.get(l.getItemCode()).groupCode(), l.getQuantity(), l.getUnitPrice(), l.getPack() != null)).toList());
        for (var i = 0; i < open.size(); i++) {
            var offer = applied.get(i);
            if (offer != null) {
                open.get(i).applyOffer(offer.offer().code(), offer.offer().name(), offer.discount());
            }
        }
    }

    /** Null for units. */
    private static PackInfo pack(SellingInfo item, String name) {
        if (name == null) {
            return null;
        }
        return item.packs().stream().filter(p -> p.name().equalsIgnoreCase(name)).findFirst().orElseThrow(() -> PosErrors.packNotFound(item.itemCode(), name).toException());
    }

    private PosPayment payment(SalePaymentRequest r) {
        var method = store.byCode(PaymentMethod.class, code(r.methodCode()));
        if (method == null || !method.isActive()) {
            throw PosErrors.methodNotFound(code(r.methodCode())).toException();
        }
        return new PosPayment(method, r.amount(), r.reference());
    }

    public SaleDto cancelSale(UUID id, VoidSaleRequest r) {
        var shift = store.lock(Shift.class, foundSale(id).getShiftId());
        var sale = store.lock(PosSale.class, id);
        sale.cancel(shift, r.reason());
        store.flush();
        return SaleDto.of(sale);
    }

    // ---- Finding them

    private List<PosSale> salesOf(Shift shift) { return store.list(PosSale.class, "select s from PosSale s where s.shiftId = ?1 order by s.number", shift.getId()); }

    private PosSale foundSale(UUID id) {
        var sale = store.find(PosSale.class, id);
        if (sale == null) {
            throw PosErrors.saleNotFound(id).toException();
        }
        return sale;
    }

    private static boolean countsBlind(Shift shift) { return !shift.isClosed() && !seesAll(); }

    private static boolean seesAll() { return CurrentUser.get().has(ALL_SHIFTS); }

    /** Found, and one this user may work on. */
    static Shift usable(Shift shift, UUID id) {
        if (!found(shift, id).isOf(CurrentUser.userName()) && !seesAll()) {
            throw PosErrors.shiftNotYours(shift.getNumber()).toException();
        }
        return shift;
    }

    private static Shift found(Shift shift, UUID id) {
        if (shift == null) {
            throw PosErrors.shiftNotFound(id).toException();
        }
        return shift;
    }
}
