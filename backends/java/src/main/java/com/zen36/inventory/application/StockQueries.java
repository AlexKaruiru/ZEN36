package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.inventory.application.InventoryDtos.*;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.domain.InvErrors;
import com.zen36.inventory.domain.Item;
import com.zen36.inventory.domain.ItemGroup;
import com.zen36.inventory.domain.ItemPack;
import com.zen36.inventory.domain.Warehouse;
import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What is where: balances, the stock card, what to reorder, and the lists for other modules. */
@Service
@Transactional(readOnly = true)
public class StockQueries implements InventoryCatalog {

    private static final int MAX_MOVES = 5000;

    /** Rows as the queries give them. */
    public record Held(String itemCode, String itemName, String unit, String warehouseCode, BigDecimal quantity, BigDecimal value, LocalDate lastMoveDate) { }

    public record HeldInAll(UUID itemId, BigDecimal quantity) { }

    private final Store store;

    StockQueries(Store store) { this.store = store; }

    public List<StockBalanceDto> balances(String itemCode, String warehouseCode, boolean includeZero) {
        var args = new ArrayList<Object>();
        var where = where(args, "i.code", "=", itemCode == null ? null : code(itemCode)) + where(args, "w.code", "=", warehouseCode == null ? null : code(warehouseCode));
        return store.list(Held.class, "select new com.zen36.inventory.application.StockQueries$Held(i.code, i.name, i.unit, w.code, b.quantity, b.value, b.lastMoveDate)"
            + " from StockBalance b join Item i on i.id = b.itemId join Warehouse w on w.id = b.warehouseId where 1 = 1" + where + (includeZero ? "" : " and b.quantity <> 0")
            + " order by i.code, w.code", args.toArray()).stream()
            .map(h -> new StockBalanceDto(h.itemCode(), h.itemName(), h.unit(), h.warehouseCode(), h.quantity(), h.value(), average(h), h.lastMoveDate())).toList();
    }

    /** Stock card: every movement of the item, with the balance after each. */
    public List<StockMoveDto> moves(String itemCode, String warehouseCode, LocalDate start, LocalDate end) {
        var item = store.byCode(Item.class, code(itemCode));
        if (item == null) {
            throw InvErrors.itemNotFound(itemCode).toException();
        }
        var args = new ArrayList<Object>(List.of(item.getId()));
        var where = where(args, "w.code", "=", warehouseCode == null ? null : code(warehouseCode)) + where(args, "m.date", ">=", start) + where(args, "m.date", "<=", end);
        return store.top(StockMoveDto.class, MAX_MOVES, "select new com.zen36.inventory.application.InventoryDtos$StockMoveDto(m.date, m.documentId, m.documentNumber, m.kind, w.code,"
            + " m.quantity, m.value, m.quantityAfter, m.valueAfter) from StockMove m join Warehouse w on w.id = m.warehouseId where m.itemId = ?1" + where + " order by m.date, m.id",
            args.toArray());
    }

    /** Active items at or below their reorder level, all warehouses together. */
    public List<ReorderRowDto> reorder() {
        var held = store.list(HeldInAll.class, "select new com.zen36.inventory.application.StockQueries$HeldInAll(b.itemId, sum(b.quantity)) from StockBalance b group by b.itemId").stream()
            .collect(Collectors.toMap(HeldInAll::itemId, HeldInAll::quantity));
        return store.list(Item.class, "select i from Item i where i.isActive = true and i.reorderLevel is not null order by i.code").stream()
            .map(i -> new ReorderRowDto(i.getCode(), i.getName(), i.getUnit(), orZero(held.get(i.getId())), i.getReorderLevel()))
            .filter(r -> r.onHand().compareTo(r.reorderLevel()) <= 0).toList();
    }

    @Override
    public List<ItemInfo> items(Collection<String> codes) {
        return store.list(Item.class, "select i from Item i where i.code in ?1", codes.stream().map(com.zen36.sharedkernel.Checks::code).distinct().toList()).stream().map(StockQueries::info).toList();
    }

    @Override
    public WarehouseInfo warehouse(String code) {
        var warehouse = store.byCode(Warehouse.class, code(code));
        return warehouse == null ? null : info(warehouse);
    }

    // Sorted here: the database sorts "a-b" and "ab" by its own language, other modules' lists do not.
    @Override
    public List<ItemInfo> allItems() { return store.list(Item.class, "select i from Item i").stream().map(StockQueries::info).sorted(Comparator.comparing(ItemInfo::code)).toList(); }

    @Override
    public List<WarehouseInfo> allWarehouses() {
        return store.list(Warehouse.class, "select w from Warehouse w").stream().map(StockQueries::info).sorted(Comparator.comparing(WarehouseInfo::code)).toList();
    }

    @Override
    public List<OnHandInfo> onHand(String warehouseCode) {
        var held = balances(null, code(warehouseCode), false).stream().collect(Collectors.toMap(StockBalanceDto::itemCode, StockBalanceDto::quantity));
        return allItems().stream().filter(ItemInfo::isActive).map(i -> new OnHandInfo(i.code(), i.name(), i.unit(), orZero(held.get(i.code())))).toList();
    }

    @Override
    public List<SellingInfo> selling(Collection<String> codes) {
        var found = codes == null ? store.list(Item.class, "select i from Item i where i.isActive = true") : store.list(Item.class, "select i from Item i where i.isActive = true and i.code in ?1", codes);
        var groups = store.list(ItemGroup.class, "select g from ItemGroup g").stream().collect(Collectors.toMap(ItemGroup::getCode, ItemGroup::getName));
        return found.stream().map(i -> new SellingInfo(i.getCode(), i.getGroupCode() == null ? null : groups.get(i.getGroupCode()), i.getPrice(), i.getTaxCode(), i.barcodesOf(null),
            i.getPacks().stream().sorted(Comparator.comparing(ItemPack::getQuantity))
                .map(p -> new PackInfo(p.getName(), p.getQuantity(), p.priceWith(i.getPrice()), i.barcodesOf(p.getName()))).toList())).toList();
    }

    private static ItemInfo info(Item i) { return new ItemInfo(i.getCode(), i.getName(), i.getUnit(), i.isActive()); }

    private static WarehouseInfo info(Warehouse w) { return new WarehouseInfo(w.getCode(), w.getName(), w.isActive()); }

    private static BigDecimal average(Held h) {
        return h.quantity().signum() == 0 ? BigDecimal.ZERO : h.value().divide(h.quantity(), MathContext.DECIMAL128).setScale(6, RoundingMode.HALF_EVEN);
    }

    /** Nothing for a filter that was not given; names come from code, values are parameters. */
    private static String where(List<Object> args, String field, String is, Object value) {
        if (value == null) {
            return "";
        }
        args.add(value);
        return " and " + field + " " + is + " ?" + args.size();
    }
}
