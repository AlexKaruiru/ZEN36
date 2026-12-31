package com.zen36.pos.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.inventory.contracts.InventoryCatalog.SellingInfo;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.Offers;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.TaxCalculator.TaxCodeInfo;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.pos.application.PosDtos.*;
import com.zen36.pos.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.OffsetDateTime;
import java.util.Comparator;
import java.util.List;
import java.util.stream.Collectors;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Payment methods and tills, and what a till can sell. */
@Service
@Transactional
public class TillSetupService {

    private static final Duration PRICE_MEMORY = Duration.ofDays(90);

    private final Store store;
    private final ChartOfAccounts chart;
    private final InventoryCatalog catalog;
    private final Offers offers;
    private final TaxCalculator taxes;
    private final JdbcClient jdbc;

    TillSetupService(Store store, ChartOfAccounts chart, InventoryCatalog catalog, Offers offers, TaxCalculator taxes, JdbcClient jdbc) {
        this.store = store;
        this.chart = chart;
        this.catalog = catalog;
        this.offers = offers;
        this.taxes = taxes;
        this.jdbc = jdbc;
    }

    @Transactional(readOnly = true)
    public List<PaymentMethodDto> methods() { return store.list(PaymentMethod.class, "select m from PaymentMethod m order by m.code").stream().map(PaymentMethodDto::of).toList(); }

    public PaymentMethodDto createMethod(CreatePaymentMethodRequest r) {
        var method = PaymentMethod.create(r.code(), r.name(), r.kind(), r.accountCode());
        if (method.getAccountCode() != null) {
            checkAsset(method.getAccountCode());
        }
        store.add(method);
        store.flushOr(PosErrors.methodExists(method.getCode()));
        return PaymentMethodDto.of(method);
    }

    public PaymentMethodDto setMethodActive(String code, SetActiveRequest r) {
        var method = store.byCode(PaymentMethod.class, code(code));
        if (method == null) {
            throw PosErrors.methodNotFound(code).toException();
        }
        method.setActive(r.isActive());
        store.flush();
        return PaymentMethodDto.of(method);
    }

    @Transactional(readOnly = true)
    public List<TillDto> tills() {
        var open = store.list(Shift.class, "select s from Shift s where s.status = ?1", ShiftStatus.Open).stream().collect(Collectors.toMap(Shift::getTillId, Shift::getId));
        return store.list(Till.class, "select t from Till t order by t.code").stream().map(t -> TillDto.of(t, open.get(t.getId()))).toList();
    }

    public TillDto createTill(CreateTillRequest r) {
        var till = Till.create(r.code(), r.name(), r.warehouseCode(), r.cashAccountCode());
        var warehouse = catalog.warehouse(till.getWarehouseCode());
        if (warehouse == null || !warehouse.isActive()) {
            throw PosErrors.warehouseNotFound(till.getWarehouseCode()).toException();
        }
        checkAsset(till.getCashAccountCode());
        store.add(till);
        store.flushOr(PosErrors.tillExists(till.getCode()));
        return TillDto.of(till, null);
    }

    public TillDto setTillActive(String code, SetActiveRequest r) {
        var till = till(code);
        till.setActive(r.isActive());
        store.flush();
        var shift = openShift(store, till);
        return TillDto.of(till, shift == null ? null : shift.getId());
    }

    /** Null when nobody has it open. */
    static Shift openShift(Store store, Till till) {
        return store.first(Shift.class, "select s from Shift s where s.tillId = ?1 and s.status = ?2", till.getId(), ShiftStatus.Open);
    }

    private Till till(String code) {
        var till = store.byCode(Till.class, code(code));
        if (till == null) {
            throw PosErrors.tillNotFound(code(code)).toException();
        }
        return till;
    }

    private void checkAsset(String account) {
        var found = chart.accounts(List.of(account));
        if (found.isEmpty() || !found.getFirst().isActive() || !found.getFirst().type().equals("Asset")) {
            throw PosErrors.accountInvalid(account).toException();
        }
    }

    // ---- What a till can sell

    private record LastPrice(String itemCode, BigDecimal unitPrice, String taxCode) { }

    private record Sold(String itemCode, BigDecimal quantity) { }

    /** For cashiers, who may see neither inventory nor the ledger. */
    // Not yet: price lists of Sales. An item without a price of its own is offered at the price it last sold for.
    @Transactional(readOnly = true)
    public TillCatalogDto catalog(String tillCode) {
        var till = till(tillCode);
        var usable = taxes.usable();
        var taxCodes = usable.stream().map(TaxCodeInfo::code).collect(Collectors.toSet());
        var sold = jdbc.sql("""
            SELECT l.item_code, SUM(l.quantity * l.pack_size) AS quantity FROM pos.sale_lines l
              JOIN pos.sales s ON s.id = l.sale_id JOIN pos.shifts sh ON sh.id = s.shift_id JOIN pos.tills t ON t.id = sh.till_id
             WHERE t.warehouse_code = ? AND NOT sh.posted AND sh.stock_issue_number IS NULL AND s.status = 'Completed' GROUP BY l.item_code
            """).param(till.getWarehouseCode()).query(Sold.class).list().stream().collect(Collectors.toMap(Sold::itemCode, Sold::quantity));
        var prices = jdbc.sql("""
            SELECT DISTINCT ON (l.item_code) l.item_code, l.unit_price, l.tax_code FROM pos.sale_lines l JOIN pos.sales s ON s.id = l.sale_id
             WHERE s.sold_at >= ? AND s.status = 'Completed' AND l.unit_price > 0 AND l.pack IS NULL ORDER BY l.item_code, s.sold_at DESC, l.line_no DESC
            """).param(Timestamp.from(Instant.now().minus(PRICE_MEMORY))).query(LastPrice.class).list().stream().collect(Collectors.toMap(LastPrice::itemCode, p -> p));
        var selling = catalog.selling(null).stream().collect(Collectors.toMap(SellingInfo::itemCode, s -> s));
        var now = BusinessTime.local(OffsetDateTime.now());
        var today = offers.on(now.toLocalDate()).stream().sorted(Comparator.comparing(o -> o.rule().code())).map(o -> {
            var r = o.rule();
            return new TillOfferDto(r.code(), r.name(), r.kind(), r.value(), r.quantity(), r.freeQuantity(), r.items(), r.groups(), o.from(), o.to());
        }).toList();
        return new TillCatalogDto(catalog.onHand(till.getWarehouseCode()).stream().map(i -> {
            var last = prices.get(i.itemCode());
            var how = selling.get(i.itemCode());
            return new TillItemDto(i.itemCode(), i.itemName(), i.unit(), i.quantity().subtract(sold.getOrDefault(i.itemCode(), BigDecimal.ZERO)), last == null ? null : last.unitPrice(),
                last != null && taxCodes.contains(last.taxCode()) ? last.taxCode() : null, how.groupCode(), how.groupName(), how.price(), how.taxCode(), how.barcodes(),
                how.packs().stream().map(p -> new TillPackDto(p.name(), p.quantity(), p.price(), p.barcodes())).toList());
        }).toList(), usable.stream().map(t -> new TillTaxCodeDto(t.code(), t.name(), t.rate())).toList(), today, now.getOffset().getTotalSeconds() / 60);
    }
}
