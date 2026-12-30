package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.inventory.application.InventoryDtos.*;
import com.zen36.inventory.domain.InvErrors;
import com.zen36.inventory.domain.Item;
import com.zen36.inventory.domain.ItemGroup;
import com.zen36.inventory.domain.ItemPack;
import com.zen36.inventory.domain.Warehouse;
import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.TaxCalculator;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Items and warehouses. */
@Service
@Transactional
public class InventorySetupService {

    private final Store store;
    private final DocumentNumbers locks;
    private final ChartOfAccounts chart;
    private final TaxCalculator taxes;

    InventorySetupService(Store store, DocumentNumbers locks, ChartOfAccounts chart, TaxCalculator taxes) {
        this.store = store;
        this.locks = locks;
        this.chart = chart;
        this.taxes = taxes;
    }

    @Transactional(readOnly = true)
    public List<StockAccountDto> accounts() { return chart.activeAccounts().stream().map(a -> new StockAccountDto(a.code(), a.name(), a.type())).toList(); }

    @Transactional(readOnly = true)
    public List<ItemTaxCodeDto> taxCodes() { return taxes.usable().stream().filter(t -> t.forSales()).map(t -> new ItemTaxCodeDto(t.code(), t.name(), t.rate())).toList(); }

    @Transactional(readOnly = true)
    public List<WarehouseDto> warehouses() { return store.list(Warehouse.class, "select w from Warehouse w order by w.code").stream().map(WarehouseDto::of).toList(); }

    @Transactional(readOnly = true)
    public WarehouseDto getWarehouse(String code) { return WarehouseDto.of(warehouse(code)); }

    public WarehouseDto createWarehouse(CreateWarehouseRequest r) {
        var warehouse = Warehouse.create(r.code(), r.name());
        if (store.byCode(Warehouse.class, warehouse.getCode()) != null) {
            throw InvErrors.warehouseExists(warehouse.getCode()).toException();
        }
        store.add(warehouse);
        store.flushOr(InvErrors.warehouseExists(warehouse.getCode()));
        return WarehouseDto.of(warehouse);
    }

    public WarehouseDto updateWarehouse(String code, UpdateWarehouseRequest r) {
        locks.lock(StockService.POSTING_LOCK); // stock posting takes the same lock, so "has stock" cannot change under us
        var warehouse = warehouse(code);
        if (warehouse.isActive() && !r.isActive() && hasStock("warehouseId", warehouse.getId())) {
            throw InvErrors.warehouseHasStock(warehouse.getCode()).toException();
        }
        warehouse.update(r.name(), r.isActive());
        store.flush();
        return WarehouseDto.of(warehouse);
    }

    @Transactional(readOnly = true)
    public List<ItemDto> items(boolean includeInactive) {
        return store.list(Item.class, "select i from Item i" + (includeInactive ? "" : " where i.isActive = true") + " order by i.code").stream().map(ItemDto::of).toList();
    }

    @Transactional(readOnly = true)
    public ItemDto getItem(String code) { return ItemDto.of(item(code)); }

    public ItemDto createItem(CreateItemRequest r) {
        var item = Item.create(r.code(), r.name(), r.unit(), r.inventoryAccountCode(), r.adjustmentAccountCode(), r.reorderLevel());
        checkAccounts(item);
        if (store.byCode(Item.class, item.getCode()) != null) {
            throw InvErrors.itemExists(item.getCode()).toException();
        }
        applySelling(item, new ItemSellingRequest(r.groupCode(), r.price(), r.taxCode(), clean(r.barcode()) == null ? List.of() : List.of(r.barcode()), List.of()));
        item.setTracksBatches(Boolean.TRUE.equals(r.tracksBatches()));
        item.setWeight(r.weight());
        store.add(item);
        store.flushOr(InvErrors.itemExists(item.getCode()));
        return ItemDto.of(item);
    }

    /** Group, price, tax, barcodes and packs; replaces what was there. */
    public ItemDto setSelling(String code, ItemSellingRequest r) {
        var item = item(code);
        applySelling(item, r);
        store.flushOr(InvErrors.barcodeTaken(String.join(", ", item.allBarcodes()), "saved at the same moment")); // the check above names the item in every other case
        return ItemDto.of(item);
    }

    private void applySelling(Item item, ItemSellingRequest r) {
        var groupBefore = item.getGroupCode();
        var taxBefore = item.getTaxCode();
        item.setSelling(r.groupCode(), r.price(), r.taxCode(), orEmpty(r.barcodes()),
            orEmpty(r.packs()).stream().map(p -> new ItemPack.Spec(p.name(), p.quantity(), p.price(), orEmpty(p.barcodes()))).toList());
        // What it had already may stay, also when it is no longer in use.
        var group = item.getGroupCode();
        if (group != null && !group.equals(groupBefore)) {
            var found = store.byCode(ItemGroup.class, group);
            if (found == null || !found.isActive()) {
                throw InvErrors.groupNotFound(group).toException();
            }
        }
        var tax = item.getTaxCode();
        if (tax != null && !tax.equals(taxBefore) && taxes.usable().stream().noneMatch(t -> t.code().equals(tax) && t.forSales())) {
            throw InvErrors.taxCodeUnusable(tax).toException();
        }
        checkCodesFree(item);
    }

    private record Taken(String code, String itemCode) { }

    /** Its code and barcodes are neither the code nor a barcode of another item: a till must never have to guess. */
    private void checkCodesFree(Item item) {
        var codes = new ArrayList<>(item.allBarcodes());
        codes.add(item.getCode());
        var other = store.first(String.class, "select i.code from Item i where i.id <> ?1 and i.code in ?2", item.getId(), codes);
        var taken = other != null ? new Taken(other, other) : takenBarcode(item, codes);
        if (taken != null) {
            throw InvErrors.barcodeTaken(taken.code(), taken.itemCode()).toException();
        }
    }

    private Taken takenBarcode(Item item, List<String> codes) {
        var row = store.first(Object[].class, "select b.code, b.item.code from ItemBarcode b where b.item.id <> ?1 and b.code in ?2", item.getId(), codes);
        return row == null ? null : new Taken((String) row[0], (String) row[1]);
    }

    private static <T> List<T> orEmpty(List<T> list) { return list == null ? List.of() : list; }

    @Transactional(readOnly = true)
    public List<ItemGroupDto> groups() { return store.list(ItemGroup.class, "select g from ItemGroup g order by g.code").stream().map(ItemGroupDto::of).toList(); }

    public ItemGroupDto createGroup(CreateItemGroupRequest r) {
        var group = ItemGroup.create(r.code(), r.name());
        store.add(group);
        store.flushOr(InvErrors.groupExists(group.getCode()));
        return ItemGroupDto.of(group);
    }

    public ItemGroupDto updateGroup(String code, UpdateItemGroupRequest r) {
        var group = store.byCode(ItemGroup.class, code(code));
        if (group == null) {
            throw InvErrors.groupNotFound(code).toException();
        }
        group.update(r.name(), r.isActive());
        store.flush();
        return ItemGroupDto.of(group);
    }

    public ItemDto updateItem(String code, UpdateItemRequest r) {
        locks.lock(StockService.POSTING_LOCK);
        var item = item(code);
        var accountsChange = !item.getInventoryAccountCode().equals(trimmed(r.inventoryAccountCode())) || !item.getAdjustmentAccountCode().equals(trimmed(r.adjustmentAccountCode()));
        var batchesChange = r.tracksBatches() != null && r.tracksBatches() != item.isTracksBatches();
        if ((accountsChange || batchesChange || item.isActive() && !r.isActive()) && hasStock("itemId", item.getId())) {
            throw InvErrors.itemHasStock(item.getCode()).toException();
        }
        item.updateDetails(r.name(), r.unit(), r.reorderLevel(), r.isActive());
        item.setWeight(r.weight());
        if (batchesChange) {
            item.setTracksBatches(r.tracksBatches());
        }
        if (accountsChange) {
            item.setAccounts(r.inventoryAccountCode(), r.adjustmentAccountCode());
            checkAccounts(item);
        }
        store.flush();
        return ItemDto.of(item);
    }

    private void checkAccounts(Item item) {
        InvAccounts.CHECKS.check(chart, new Wanted(item.getInventoryAccountCode(), InvAccounts.ASSET), new Wanted(item.getAdjustmentAccountCode(), InvAccounts.INCOME_OR_EXPENSE));
    }

    private boolean hasStock(String of, UUID id) { return store.first(UUID.class, "select b.id from StockBalance b where b." + of + " = ?1 and b.quantity <> 0", id) != null; }

    private Warehouse warehouse(String code) {
        var warehouse = store.byCode(Warehouse.class, code(code));
        if (warehouse == null) {
            throw InvErrors.warehouseNotFound(code).toException();
        }
        return warehouse;
    }

    private Item item(String code) {
        var item = store.byCode(Item.class, code(code));
        if (item == null) {
            throw InvErrors.itemNotFound(code).toException();
        }
        return item;
    }

    private static String trimmed(String value) { return value == null ? null : value.trim(); }
}
