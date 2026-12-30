package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.StockReservations;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.sales.application.SalesDtos.OrderStockDto;
import com.zen36.sales.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.temporal.ChronoUnit;
import java.util.List;
import java.util.TreeMap;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** May this customer order more, and is there stock for it? Also tells inventory what approved orders have reserved. */
@Service
@Transactional(readOnly = true)
public class OrderChecks implements StockReservations {

    private final Store store;
    private final Receivables receivables;
    private final TaxCalculator taxes;
    private final InventoryCatalog stock;
    private final Live<SalesOptions> options;

    OrderChecks(Store store, Receivables receivables, TaxCalculator taxes, InventoryCatalog stock, Live<SalesOptions> options) {
        this.store = store;
        this.receivables = receivables;
        this.taxes = taxes;
        this.stock = stock;
        this.options = options;
    }

    /** Null when the company does not check credit. */
    public CustomerStanding standing(SalesOrder order) {
        var o = options.get();
        var credit = o.checkCredit() ? receivables.credit(order.getCustomerCode()) : null;
        if (credit == null) {
            return null;
        }
        var rates = taxes.usable().stream().collect(Collectors.toMap(TaxCalculator.TaxCodeInfo::code, TaxCalculator.TaxCodeInfo::rate));
        var others = store.list(SalesOrder.class, "select o from SalesOrder o where o.customerCode = ?1 and o.status = ?2 and (o.state = ?3 or (o.state = ?4 and exists"
            + " (select 1 from SalesOrderLine l where l.parent = o and l.delivered > l.returned + l.invoiced)))", order.getCustomerCode(), ApprovalStatus.Approved, OrderState.Open, OrderState.Closed)
            .stream().filter(x -> !x.getId().equals(order.getId())).map(x -> x.unbilled(rates, o.amountDecimals())).reduce(BigDecimal.ZERO, BigDecimal::add);
        var late = credit.oldestDueDate() == null ? 0 : (int) Math.max(0, ChronoUnit.DAYS.between(credit.oldestDueDate(), BusinessTime.today()));
        return new CustomerStanding(credit.limit(), credit.owes(), others, order.unbilled(rates, o.amountDecimals()), credit.overdue(), late, o.overdueDaysAllowed());
    }

    /** By item, what the order still has to deliver; empty when nothing. Orders approved first are served first. */
    public List<OrderStockDto> stock(SalesOrder order) {
        if (order.getWarehouseCode() == null || order.getState() != OrderState.Open) {
            return List.of();
        }
        var needed = new TreeMap<String, BigDecimal>();
        order.getLines().stream().filter(l -> l.isStock() && l.toDeliver().signum() > 0).forEach(l -> needed.merge(l.getItemCode(), l.toDeliver(), BigDecimal::add));
        if (needed.isEmpty()) {
            return List.of();
        }
        var held = stock.onHand(order.getWarehouseCode()).stream().collect(Collectors.toMap(InventoryCatalog.OnHandInfo::itemCode, InventoryCatalog.OnHandInfo::quantity));
        var reserved = (options.get().reserveStock() ? promised() : List.<SalesOrderLine>of()).stream()
            .filter(l -> l.getParent().getWarehouseCode().equals(order.getWarehouseCode()) && order.comesAfter(l.getParent()))
            .collect(Collectors.toMap(SalesOrderLine::getItemCode, SalesOrderLine::toDeliver, BigDecimal::add));
        return needed.entrySet().stream().map(n -> OrderStockDto.of(n.getKey(), n.getValue(), orZero(held.get(n.getKey())), orZero(reserved.get(n.getKey())))).toList();
    }

    /** Why this delivery would take stock that was promised to orders approved earlier; null when it does not. Too little stock altogether is for inventory to refuse. */
    public String promisedToOthers(SalesOrder order, Delivery delivery) {
        if (!options.get().reserveStock()) {
            return null;
        }
        var wanted = new TreeMap<String, BigDecimal>();
        delivery.getLines().stream().filter(l -> l.getItemCode() != null).forEach(l -> wanted.merge(l.getItemCode(), l.getQuantity(), BigDecimal::add));
        return stock(order).stream()
            .filter(s -> wanted.containsKey(s.itemCode()) && s.reserved().signum() > 0 && wanted.get(s.itemCode()).compareTo(s.free()) > 0 && wanted.get(s.itemCode()).compareTo(s.onHand()) <= 0)
            .findFirst().map(s -> s.itemCode() + ": " + plain(s.onHand()) + " in stock, but " + plain(s.reserved()) + " is reserved for orders approved earlier.").orElse(null);
    }

    @Override
    public List<Reserved> reserved() {
        return options.get().reserveStock() ? promised().stream().map(l -> new Reserved(l.getItemCode(), l.getParent().getWarehouseCode(), l.toDeliver())).toList() : List.of();
    }

    /** What approved, open orders still have to deliver from stock. */
    private List<SalesOrderLine> promised() {
        return store.list(SalesOrderLine.class, "select l from SalesOrderLine l join fetch l.parent o where o.status = ?1 and o.state = ?2 and l.itemCode is not null and l.quantity > l.delivered",
            ApprovalStatus.Approved, OrderState.Open);
    }

    private static String plain(BigDecimal value) { return value.stripTrailingZeros().toPlainString(); }
}
