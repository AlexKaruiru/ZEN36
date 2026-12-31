package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.orZero;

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

    /** type: Asset, Liability, Equity, Income or Expense. */
    public record StockAccountDto(String code, String name, String type) { }

    public record WarehouseDto(UUID id, String code, String name, boolean isActive, boolean isTransit) {
        static WarehouseDto of(Warehouse w) { return new WarehouseDto(w.getId(), w.getCode(), w.getName(), w.isActive(), w.isTransit()); }
    }

    public record CreateWarehouseRequest(@NotBlank @Size(max = 30) String code, @NotBlank @Size(max = 200) String name) { }

    public record UpdateWarehouseRequest(String name, boolean isActive) { }

    public record ItemDto(UUID id, String code, String name, String unit, String inventoryAccountCode, String adjustmentAccountCode, BigDecimal reorderLevel, boolean isActive,
                          String groupCode, BigDecimal price, String taxCode, List<String> barcodes, List<ItemPackDto> packs, boolean tracksBatches, BigDecimal weight) {
        static ItemDto of(Item i) {
            return new ItemDto(i.getId(), i.getCode(), i.getName(), i.getUnit(), i.getInventoryAccountCode(), i.getAdjustmentAccountCode(), i.getReorderLevel(), i.isActive(),
                i.getGroupCode(), i.getPrice(), i.getTaxCode(), i.barcodesOf(null),
                i.getPacks().stream().sorted(Comparator.comparing(ItemPack::getQuantity)).map(p -> new ItemPackDto(p.getName(), p.getQuantity(), p.getPrice(), i.barcodesOf(p.getName()))).toList(), i.isTracksBatches(), i.getWeight());
        }
    }

    public record CreateItemRequest(@NotBlank @Size(max = 30) String code, @NotBlank @Size(max = 200) String name, @NotBlank @Size(max = 20) String unit,
                                    @NotBlank @Size(max = 20) String inventoryAccountCode, @NotBlank @Size(max = 20) String adjustmentAccountCode, @PositiveOrZero BigDecimal reorderLevel, String groupCode, BigDecimal price, String taxCode,
                                    String barcode, Boolean tracksBatches, BigDecimal weight) { }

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

    /** Accounts and batches can change only while the item has no stock. tracksBatches: null leaves it as it is. weight: of one unit, in kg; null: not known. */
    public record UpdateItemRequest(String name, String unit, BigDecimal reorderLevel, boolean isActive, String inventoryAccountCode, String adjustmentAccountCode, Boolean tracksBatches,
                                    BigDecimal weight) { }

    /** expiryDate: last day it may be used or sold; null: it does not expire. */
    public record BatchQuantityDto(@NotNull String batch, LocalDate expiryDate, @NotNull BigDecimal quantity) {
        static BatchQuantityDto of(BatchQuantity b) { return new BatchQuantityDto(b.code(), b.expiryDate(), b.quantity()); }

        BatchQuantity toQuantity() { return new BatchQuantity(batch, expiryDate, quantity); }
    }

    /** quantity: moved; for a count, the counted quantity. unitCost: receipts need it; counts may have it, for found stock when the warehouse has none to take a cost from.
     * batches: for items kept in batches; issues and transfers may leave them out: what expires first goes. */
    public record StockDocumentLineRequest(@NotBlank @Size(max = 30) String itemCode, @NotNull @PositiveOrZero BigDecimal quantity, BigDecimal unitCost,
                                           List<@NotNull @Valid BatchQuantityDto> batches) { }

    /** travels: transfers: the goods are on the way until they are received on arrival; false: they are there at once. */
    public record CreateStockDocumentRequest(@NotNull StockDocumentKind kind, @NotNull LocalDate date, @NotBlank @Size(max = 30) String warehouseCode, @Size(max = 30) String toWarehouseCode,
                                             @Size(max = 20) String contraAccountCode, @Size(max = 50) String reference, @Size(max = 500) String notes,
                                             @NotEmpty @Size(max = StockDocument.MAX_LINES) List<@NotNull @Valid StockDocumentLineRequest> lines, boolean travels) {
        CreateStockDocumentRequest(StockDocumentKind kind, LocalDate date, String warehouseCode, String toWarehouseCode, String contraAccountCode, String reference, String notes,
                                   List<StockDocumentLineRequest> lines) {
            this(kind, date, warehouseCode, toWarehouseCode, contraAccountCode, reference, notes, lines, false);
        }
    }

    public record StockDocumentLineDto(UUID itemId, String itemCode, BigDecimal quantity, BigDecimal unitCost, BigDecimal quantityChange, BigDecimal value,
                                       List<BatchQuantityDto> batches, BigDecimal addedCost, BigDecimal missing) {
        static StockDocumentLineDto of(StockDocumentLine l) {
            return new StockDocumentLineDto(l.getItemId(), l.getItemCode(), l.getQuantity(), l.getUnitCost(), l.getQuantityChange(), l.getValue(),
                l.batches().stream().map(BatchQuantityDto::of).toList(), l.getAddedCost(), l.getMissing());
        }
    }

    public record StockDocumentDto(UUID id, String number, StockDocumentKind kind, LocalDate date, String warehouseCode, String toWarehouseCode, String contraAccountCode, String reference,
                                   String notes, BigDecimal totalValue, ApprovalStatus status, UUID journalId, OffsetDateTime postedAt, String postingError, String verifiedBy,
                                   OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt,
                                   List<StockDocumentLineDto> lines, String party, boolean travels, UUID transferId) {
        static StockDocumentDto of(StockDocument d) {
            return new StockDocumentDto(d.getId(), d.getNumber(), d.getKind(), d.getDate(), d.getWarehouseCode(), d.getToWarehouseCode(), d.getContraAccountCode(), d.getReference(),
                d.getNotes(), d.getTotalValue(), d.getStatus(), d.getJournalId(), d.getPostedAt(), d.getPostingError(), d.getVerifiedBy(), d.getVerifiedAt(), d.getVerifierRemarks(),
                d.getCreatedBy(), d.getCreatedAt(), d.getMaker(), d.changedAt(), d.getLines().stream().map(StockDocumentLineDto::of).toList(), d.getParty(), d.isTravels(),
                d.getKind() == StockDocumentKind.Arrival ? d.getReversesId() : null);
        }
    }

    /** warehouseCode: null: where they were sent; else the warehouse they left, when they are turned back. */
    public record CreateArrivalRequest(@NotNull UUID transferId, @NotNull LocalDate date, @Size(max = 30) String warehouseCode, @Size(max = 500) String notes,
                                       @NotEmpty @Size(max = StockDocument.MAX_LINES) List<@NotNull @Valid ArrivalLineRequest> lines) { }

    /** quantity: came in. missing: will not come any more: written off to the item's adjustment account. batches may be left out: what expires first came in. */
    public record ArrivalLineRequest(@NotBlank @Size(max = 30) String itemCode, BigDecimal quantity, BigDecimal missing, List<@NotNull ArrivalBatchRequest> batches) {
        OnTheWay.Line toLine() {
            return new OnTheWay.Line(com.zen36.sharedkernel.Checks.code(itemCode), orZero(quantity), orZero(missing),
                batches == null ? null : batches.stream().map(b -> new OnTheWay.Batch(b.batch(), null, orZero(b.quantity()), orZero(b.missing()))).toList());
        }
    }

    public record ArrivalBatchRequest(String batch, BigDecimal quantity, BigDecimal missing) { }

    /** A transfer whose goods travel. value: of what is still on the way. */
    public record OnTheWayDto(UUID transferId, String number, LocalDate date, String warehouseCode, String toWarehouseCode, String reference, String notes, BigDecimal value,
                              List<OnTheWayLineDto> lines, List<ArrivalDto> arrivals) {
        /** arrivals: all but the rejected ones, by number. */
        static OnTheWayDto of(StockDocument t, List<StockDocument> arrivals, java.util.Map<UUID, Item> items) {
            var left = OnTheWay.of(t, arrivals);
            return new OnTheWayDto(t.getId(), t.getNumber(), t.getDate(), t.getWarehouseCode(), t.getToWarehouseCode(), t.getReference(), t.getNotes(),
                left.stream().map(OnTheWay::value).reduce(BigDecimal.ZERO, BigDecimal::add),
                t.getLines().stream().sorted(Comparator.comparing(StockDocumentLine::getItemCode)).map(l -> {
                    var rest = left.stream().filter(x -> x.itemId().equals(l.getItemId())).findFirst().orElseThrow();
                    var item = items.get(l.getItemId());
                    return new OnTheWayLineDto(l.getItemCode(), item.getName(), item.getUnit(), l.getQuantity(), sum(arrivals, true, l, StockDocumentLine::getQuantity),
                        sum(arrivals, true, l, StockDocumentLine::getMissing), sum(arrivals, false, l, a -> a.getQuantity().add(a.getMissing())), rest.quantity(),
                        rest.batches().stream().map(BatchQuantityDto::of).toList());
                }).toList(),
                arrivals.stream().map(a -> new ArrivalDto(a.getId(), a.getNumber(), a.getDate(), a.getWarehouseCode(), a.getStatus(), a.isPosted(),
                    a.getLines().stream().anyMatch(l -> l.getMissing().signum() > 0))).toList());
        }

        private static BigDecimal sum(List<StockDocument> arrivals, boolean posted, StockDocumentLine line, java.util.function.Function<StockDocumentLine, BigDecimal> of) {
            return arrivals.stream().filter(a -> a.isPosted() == posted).flatMap(a -> a.getLines().stream()).filter(a -> a.getItemId().equals(line.getItemId())).map(of)
                .reduce(BigDecimal.ZERO, BigDecimal::add);
        }
    }

    /** sent = arrived + missing + waiting (on arrivals that are not approved yet) + left. batches: of what is left. */
    public record OnTheWayLineDto(String itemCode, String itemName, String unit, BigDecimal sent, BigDecimal arrived, BigDecimal missing, BigDecimal waiting, BigDecimal left,
                                  List<BatchQuantityDto> batches) { }

    public record ArrivalDto(UUID id, String number, LocalDate date, String warehouseCode, ApprovalStatus status, boolean posted, boolean anyMissing) { }

    /** reserved: promised to approved sales orders and not delivered yet. */
    public record StockBalanceDto(String itemCode, String itemName, String unit, String warehouseCode, BigDecimal quantity, BigDecimal value, BigDecimal averageCost, LocalDate lastMoveDate,
                                  BigDecimal reserved) { }

    /** quantity and value are signed: positive in, negative out. */
    public record StockMoveDto(LocalDate date, UUID documentId, String documentNumber, StockDocumentKind kind, String warehouseCode, BigDecimal quantity, BigDecimal value,
                               BigDecimal quantityAfter, BigDecimal valueAfter) { }

    /** daysLeft: 0 = today is the last day; below 0 = expired; null = it does not expire. value: at the average cost of the item in that warehouse. */
    public record BatchOnHandDto(String itemCode, String itemName, String unit, String batch, LocalDate expiryDate, Integer daysLeft, String warehouseCode, BigDecimal quantity,
                                 BigDecimal value) { }

    /** quantity: signed. reference: such as the delivery it belongs to. party: the customer or supplier, when known. */
    public record BatchMoveDto(LocalDate date, UUID documentId, String documentNumber, StockDocumentKind kind, String warehouseCode, BigDecimal quantity, String reference,
                               String party) { }

    public record ReorderRowDto(String itemCode, String itemName, String unit, BigDecimal onHand, BigDecimal reorderLevel) { }
}
