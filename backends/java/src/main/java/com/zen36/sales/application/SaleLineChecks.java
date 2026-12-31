package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.inventory.contracts.InventoryCatalog.ItemInfo;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.sales.application.SalesDtos.OrderLineRequest;
import com.zen36.sales.domain.LinePrice;
import com.zen36.sales.domain.PricesFor;
import com.zen36.sales.domain.SalesErrors;
import java.math.BigDecimal;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;

/** What the lines of a quote or order point to must exist: items, income accounts, tax codes. */
@Component
class SaleLineChecks {

    private final InventoryCatalog catalog;
    private final ChartOfAccounts chart;
    private final TaxCalculator taxes;

    SaleLineChecks(InventoryCatalog catalog, ChartOfAccounts chart, TaxCalculator taxes) {
        this.catalog = catalog;
        this.chart = chart;
        this.taxes = taxes;
    }

    void check(List<OrderLineRequest> lines) {
        var itemCodes = lines.stream().map(l -> code(l.itemCode())).filter(c -> !c.isEmpty()).distinct().toList();
        var items = itemCodes.isEmpty() ? Map.<String, ItemInfo>of() : catalog.items(itemCodes).stream().collect(Collectors.toMap(ItemInfo::code, i -> i));
        for (var item : itemCodes) {
            if (!items.containsKey(item)) {
                throw SalesErrors.itemNotFound(item).toException();
            }
            if (!items.get(item).isActive()) {
                throw SalesErrors.itemInactive(item).toException();
            }
        }
        SalesAccounts.CHECKS.check(chart, lines.stream().map(l -> clean(l.incomeAccountCode())).filter(Objects::nonNull).distinct().map(a -> new Wanted(a, SalesAccounts.INCOME)).toArray(Wanted[]::new));
        lines.stream().map(l -> code(l.taxCode())).filter(c -> !c.isEmpty()).distinct().forEach(c -> taxes.calculate(c, new BigDecimal(100), false));
    }

    /** Stock lines leave from a warehouse. */
    void checkWarehouse(List<OrderLineRequest> lines, String warehouseCode) {
        if (lines.stream().allMatch(l -> clean(l.itemCode()) == null)) {
            return;
        }
        if (clean(warehouseCode) == null) {
            throw SalesErrors.WAREHOUSE_REQUIRED.toException();
        }
        var warehouse = catalog.warehouse(warehouseCode);
        if (warehouse == null || !warehouse.isActive()) {
            throw SalesErrors.warehouseNotFound(warehouseCode).toException();
        }
    }

    /** What the lines are entered as, each with what the customer normally pays. */
    static List<LinePrice.Input> inputs(List<OrderLineRequest> lines, PricesFor prices) {
        return lines.stream().map(l -> new LinePrice.Input(l.itemCode(), l.incomeAccountCode(), l.description(), l.quantity(), l.unitPrice(), l.taxCode(), orZero(l.discountPercent()),
            prices.agreed(l.itemCode(), l.quantity()), null)).toList();
    }
}
