package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.inventory.application.InventoryDtos.*;
import com.zen36.inventory.domain.InvErrors;
import com.zen36.inventory.domain.Item;
import com.zen36.inventory.domain.Warehouse;
import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.ChartOfAccounts;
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

    InventorySetupService(Store store, DocumentNumbers locks, ChartOfAccounts chart) {
        this.store = store;
        this.locks = locks;
        this.chart = chart;
    }

    @Transactional(readOnly = true)
    public List<StockAccountDto> accounts() { return chart.activeAccounts().stream().map(a -> new StockAccountDto(a.code(), a.name(), a.type())).toList(); }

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
        store.add(item);
        store.flushOr(InvErrors.itemExists(item.getCode()));
        return ItemDto.of(item);
    }

    public ItemDto updateItem(String code, UpdateItemRequest r) {
        locks.lock(StockService.POSTING_LOCK);
        var item = item(code);
        var accountsChange = !item.getInventoryAccountCode().equals(trimmed(r.inventoryAccountCode())) || !item.getAdjustmentAccountCode().equals(trimmed(r.adjustmentAccountCode()));
        if ((accountsChange || item.isActive() && !r.isActive()) && hasStock("itemId", item.getId())) {
            throw InvErrors.itemHasStock(item.getCode()).toException();
        }
        item.updateDetails(r.name(), r.unit(), r.reorderLevel(), r.isActive());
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
