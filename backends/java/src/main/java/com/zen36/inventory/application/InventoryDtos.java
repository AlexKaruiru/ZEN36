package com.zen36.inventory.application;


import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.inventory.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). changedBy = the maker. */
public final class InventoryDtos {

    private InventoryDtos() { }

    /** changedAt: of the record as the checker saw it; refused when it was corrected since. Null: not checked. */
    public record ApprovalDecisionRequest(String remarks, OffsetDateTime changedAt) { }

    /** type: Asset, Liability, Equity, Income or Expense. */
    public record StockAccountDto(String code, String name, String type) { }

    public record WarehouseDto(UUID id, String code, String name, boolean isActive) {
        static WarehouseDto of(Warehouse w) { return new WarehouseDto(w.getId(), w.getCode(), w.getName(), w.isActive()); }
    }

    public record CreateWarehouseRequest(@NotBlank @Size(max = 30) String code, @NotBlank @Size(max = 200) String name) { }

    public record UpdateWarehouseRequest(String name, boolean isActive) { }

    public record ItemDto(UUID id, String code, String name, String unit, String inventoryAccountCode, String adjustmentAccountCode, BigDecimal reorderLevel, boolean isActive,
                          String groupCode, BigDecimal price, String taxCode, List<String> barcodes, List<ItemPackDto> packs) {
        static ItemDto of(Item i) {
            return new ItemDto(i.getId(), i.getCode(), i.getName(), i.getUnit(), i.getInventoryAccountCode(), i.getAdjustmentAccountCode(), i.getReorderLevel(), i.isActive(),
                i.getGroupCode(), i.getPrice(), i.getTaxCode(), i.barcodesOf(null),
                i.getPacks().stream().sorted(Comparator.comparing(ItemPack::getQuantity)).map(p -> new ItemPackDto(p.getName(), p.getQuantity(), p.getPrice(), i.barcodesOf(p.getName()))).toList());
        }
    }

    public record CreateItemRequest(@NotBlank @Size(max = 30) String code, @NotBlank @Size(max = 200) String name, @NotBlank @Size(max = 20) String unit,
                                    @NotBlank @Size(max = 20) String inventoryAccountCode, @NotBlank @Size(max = 20) String adjustmentAccountCode, @PositiveOrZero BigDecimal reorderLevel, String groupCode, BigDecimal price, String taxCode,
                                    String barcode) { }

    /** price: of the whole pack, tax included; null: the unit price times the quantity. */
    public record ItemPackDto(String name, BigDecimal quantity, BigDecimal price, List<String> barcodes) { }

    /** Replaces all of it. price: of one unit, tax included. */
    public record ItemSellingRequest(String groupCode, BigDecimal price, String taxCode, List<String> barcodes, List<@NotNull ItemPackDto> packs) { }

    public record ItemTaxCodeDto(String code, String name, BigDecimal rate) { }

    public record ItemGroupDto(UUID id, String code, String name, boolean isActive) {
        static ItemGroupDto of(ItemGroup g) { return new ItemGroupDto(g.getId(), g.getCode(), g.getName(), g.isActive()); }
    }

    public record CreateItemGroupRequest(@NotBlank @Size(max = 30) String code, @NotBlank @Size(max = 200) String name) { }

    public record UpdateItemGroupRequest(String name, boolean isActive) { }

    /** Accounts can change only while the item has no stock. */
    public record UpdateItemRequest(String name, String unit, BigDecimal reorderLevel, boolean isActive, String inventoryAccountCode, String adjustmentAccountCode) { }

    /** quantity: moved; for a count, the counted quantity. unitCost: receipts need it; counts may have it, for found stock when the warehouse has none to take a cost from. */
    public record StockDocumentLineRequest(@NotBlank @Size(max = 30) String itemCode, @NotNull @PositiveOrZero BigDecimal quantity, BigDecimal unitCost) { }

    public record CreateStockDocumentRequest(@NotNull StockDocumentKind kind, @NotNull LocalDate date, @NotBlank @Size(max = 30) String warehouseCode, @Size(max = 30) String toWarehouseCode,
                                             @Size(max = 20) String contraAccountCode, @Size(max = 50) String reference, @Size(max = 500) String notes,
                                             @NotEmpty @Size(max = StockDocument.MAX_LINES) List<@NotNull @Valid StockDocumentLineRequest> lines) { }

    public record StockDocumentLineDto(UUID itemId, String itemCode, BigDecimal quantity, BigDecimal unitCost, BigDecimal quantityChange, BigDecimal value) {
        static StockDocumentLineDto of(StockDocumentLine l) {
            return new StockDocumentLineDto(l.getItemId(), l.getItemCode(), l.getQuantity(), l.getUnitCost(), l.getQuantityChange(), l.getValue());
        }
    }

    public record StockDocumentDto(UUID id, String number, StockDocumentKind kind, LocalDate date, String warehouseCode, String toWarehouseCode, String contraAccountCode, String reference,
                                   String notes, BigDecimal totalValue, ApprovalStatus status, UUID journalId, OffsetDateTime postedAt, String postingError, String verifiedBy,
                                   OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt,
                                   List<StockDocumentLineDto> lines) {
        static StockDocumentDto of(StockDocument d) {
            return new StockDocumentDto(d.getId(), d.getNumber(), d.getKind(), d.getDate(), d.getWarehouseCode(), d.getToWarehouseCode(), d.getContraAccountCode(), d.getReference(),
                d.getNotes(), d.getTotalValue(), d.getStatus(), d.getJournalId(), d.getPostedAt(), d.getPostingError(), d.getVerifiedBy(), d.getVerifiedAt(), d.getVerifierRemarks(),
                d.getCreatedBy(), d.getCreatedAt(), d.getMaker(), d.changedAt(), d.getLines().stream().map(StockDocumentLineDto::of).toList());
        }
    }

    public record StockBalanceDto(String itemCode, String itemName, String unit, String warehouseCode, BigDecimal quantity, BigDecimal value, BigDecimal averageCost, LocalDate lastMoveDate) { }

    /** quantity and value are signed: positive in, negative out. */
    public record StockMoveDto(LocalDate date, UUID documentId, String documentNumber, StockDocumentKind kind, String warehouseCode, BigDecimal quantity, BigDecimal value,
                               BigDecimal quantityAfter, BigDecimal valueAfter) { }

    public record ReorderRowDto(String itemCode, String itemName, String unit, BigDecimal onHand, BigDecimal reorderLevel) { }
}
