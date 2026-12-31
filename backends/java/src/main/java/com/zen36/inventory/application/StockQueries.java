package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.inventory.application.InventoryDtos.*;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.StockReservations;
import com.zen36.inventory.domain.InvErrors;
import com.zen36.inventory.domain.Item;
import com.zen36.inventory.domain.ItemGroup;
import com.zen36.inventory.domain.ItemPack;
import com.zen36.inventory.domain.StockBatch;
import com.zen36.inventory.domain.Warehouse;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.beans.factory.ObjectProvider;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What is where: balances, the stock card, what to reorder, and the lists for other modules. */
@Service
@Transactional(readOnly = true)
public class StockQueries implements InventoryCatalog {

    private static final int MAX_MOVES = 5000;

    /** Rows as the queries give them. */
    public record Held(String itemCode, String itemName, String unit, String warehouseCode, BigDecimal quantity, BigDecimal value, LocalDate lastMoveDate) { }

    /** held and value: of all batches of the item there together. */
    public record HeldBatch(String itemCode, String itemName, String unit, String batch, LocalDate expiryDate, String warehouseCode, BigDecimal quantity, BigDecimal held, BigDecimal value) {
        BigDecimal valued() { return held.signum() == 0 ? BigDecimal.ZERO : value.multiply(quantity).divide(held, 2, RoundingMode.HALF_UP); }
    }

    public record HeldInAll(UUID itemId, BigDecimal quantity) { }

    private final Store store;
    private final ObjectProvider<StockReservations> reservations;

    StockQueries(Store store, ObjectProvider<StockReservations> reservations) {
        this.store = store;
        this.reservations = reservations;
    }

    public List<StockBalanceDto> balances(String itemCode, String warehouseCode, boolean includeZero) {
        var args = new ArrayList<Object>();
        var where = where(args, "i.code", "=", itemCode == null ? null : code(itemCode)) + where(args, "w.code", "=", warehouseCode == null ? null : code(warehouseCode));
        return store.list(Held.class, "select new com.zen36.inventory.application.StockQueries$Held(i.code, i.name, i.unit, w.code, b.quantity, b.value, b.lastMoveDate)"
            + " from StockBalance b join Item i on i.id = b.itemId join Warehouse w on w.id = b.warehouseId where 1 = 1" + where + (includeZero ? "" : " and b.quantity <> 0")
            + " order by i.code, w.code", args.toArray()).stream()
            .map(h -> new StockBalanceDto(h.itemCode(), h.itemName(), h.unit(), h.warehouseCode(), h.quantity(), h.value(), average(h), h.lastMoveDate(), BigDecimal.ZERO)).toList();
    }

    /** The balances, with what is promised to orders. */
    public List<StockBalanceDto> balancesAndReserved(String itemCode, String warehouseCode, boolean includeZero) {
        var reserved = reservations.stream().flatMap(r -> r.reserved().stream()).collect(Collectors.toMap(r -> List.of(r.itemCode(), r.warehouseCode()), r -> r.quantity(), BigDecimal::add));
        return balances(itemCode, warehouseCode, includeZero).stream().map(b -> new StockBalanceDto(b.itemCode(), b.itemName(), b.unit(), b.warehouseCode(), b.quantity(), b.value(),
            b.averageCost(), b.lastMoveDate(), orZero(reserved.get(List.of(b.itemCode(), b.warehouseCode()))))).toList();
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

    /** Per warehouse, what expires first at the top. expiringInDays: only what expires within so many days, expired included; null: all. */
    public List<BatchOnHandDto> batches(String itemCode, String warehouseCode, Integer expiringInDays, boolean includeZero) {
        return batchesUntil(itemCode, warehouseCode, expiringInDays == null ? null : BusinessTime.today().plusDays(Math.clamp(expiringInDays, 0, 3650)), includeZero);
    }

    private List<BatchOnHandDto> batchesUntil(String itemCode, String warehouseCode, LocalDate until, boolean includeZero) {
        var args = new ArrayList<Object>();
        var where = where(args, "i.code", "=", itemCode == null ? null : code(itemCode)) + where(args, "w.code", "=", warehouseCode == null ? null : code(warehouseCode))
            + where(args, "b.expiryDate", "<=", until);
        var today = BusinessTime.today();
        return store.list(HeldBatch.class, "select new com.zen36.inventory.application.StockQueries$HeldBatch(i.code, i.name, i.unit, b.code, b.expiryDate, w.code, h.quantity, s.quantity, s.value)"
            + " from BatchBalance h join StockBatch b on b.id = h.batchId join Item i on i.id = h.itemId join Warehouse w on w.id = h.warehouseId"
            + " join StockBalance s on s.itemId = h.itemId and s.warehouseId = h.warehouseId where 1 = 1" + where + (includeZero ? "" : " and h.quantity <> 0")
            + " order by b.expiryDate nulls last, i.code, b.code, w.code", args.toArray()).stream()
            .map(h -> new BatchOnHandDto(h.itemCode(), h.itemName(), h.unit(), h.batch(), h.expiryDate(), h.expiryDate() == null ? null : (int) ChronoUnit.DAYS.between(today, h.expiryDate()),
                h.warehouseCode(), h.quantity(), h.valued())).toList();
    }

    /** Where a batch came from and where it went, oldest first. */
    public List<BatchMoveDto> batchMoves(String itemCode, String batch) {
        var item = store.byCode(Item.class, code(itemCode));
        if (item == null) {
            throw InvErrors.itemNotFound(itemCode).toException();
        }
        var found = store.first(StockBatch.class, "select b from StockBatch b where b.itemId = ?1 and b.code = ?2", item.getId(), code(batch));
        if (found == null) {
            throw InvErrors.batchNotFound(item.getCode(), batch).toException();
        }
        return store.list(BatchMoveDto.class, "select new com.zen36.inventory.application.InventoryDtos$BatchMoveDto(m.date, d.id, d.number, d.kind, w.code, m.quantity, d.reference, d.party)"
            + " from BatchMove m join StockDocument d on d.id = m.documentId join Warehouse w on w.id = m.warehouseId where m.batchId = ?1 order by m.date, m.id", found.getId());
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
        return warehouse == null || warehouse.isTransit() ? null : info(warehouse);
    }

    // Sorted here: the database sorts "a-b" and "ab" by its own language, other modules' lists do not.
    @Override
    public List<ItemInfo> allItems() { return store.list(Item.class, "select i from Item i").stream().map(StockQueries::info).sorted(Comparator.comparing(ItemInfo::code)).toList(); }

    @Override
    public List<WarehouseInfo> allWarehouses() {
        return store.list(Warehouse.class, "select w from Warehouse w where w.isTransit = false").stream().map(StockQueries::info).sorted(Comparator.comparing(WarehouseInfo::code)).toList();
    }

    @Override
    public List<OnHandInfo> onHand(String warehouseCode) {
        var held = balances(null, code(warehouseCode), false).stream().collect(Collectors.toMap(StockBalanceDto::itemCode, StockBalanceDto::quantity));
        var expired = batchesUntil(null, warehouseCode, BusinessTime.today().minusDays(1), false).stream()
            .collect(Collectors.toMap(BatchOnHandDto::itemCode, BatchOnHandDto::quantity, BigDecimal::add));
        return allItems().stream().filter(ItemInfo::isActive).map(i -> new OnHandInfo(i.code(), i.name(), i.unit(), orZero(held.get(i.code())).subtract(orZero(expired.get(i.code()))))).toList();
    }

    @Override
    public List<SellingInfo> selling(Collection<String> codes) {
        var found = codes == null ? store.list(Item.class, "select i from Item i where i.isActive = true") : store.list(Item.class, "select i from Item i where i.isActive = true and i.code in ?1", codes);
        var groups = store.list(ItemGroup.class, "select g from ItemGroup g").stream().collect(Collectors.toMap(ItemGroup::getCode, ItemGroup::getName));
        return found.stream().map(i -> new SellingInfo(i.getCode(), i.getGroupCode(), i.getGroupCode() == null ? null : groups.get(i.getGroupCode()), i.getPrice(), i.getTaxCode(), i.barcodesOf(null),
            i.getPacks().stream().sorted(Comparator.comparing(ItemPack::getQuantity))
                .map(p -> new PackInfo(p.getName(), p.getQuantity(), p.priceWith(i.getPrice()), i.barcodesOf(p.getName()))).toList())).toList();
    }

    private static ItemInfo info(Item i) { return new ItemInfo(i.getCode(), i.getName(), i.getUnit(), i.isActive(), i.isTracksBatches(), i.getWeight()); }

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
