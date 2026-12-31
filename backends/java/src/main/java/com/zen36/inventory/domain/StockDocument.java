package com.zen36.inventory.domain;


import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * A stock movement document (approval per kind: "inv.receipt", "inv.issue", "inv.transfer", "inv.count"). Quantities are fixed when it is
 * created; values are worked out when it posts, from the balances at that moment, so approving late never uses a stale average cost. Posting is a
 * separate step: if the ledger refuses, the document stays Approved with postingError set and stock does not move.
 */
@Entity
@Table(name = "stock_documents", schema = "inv")
@SQLRestriction("is_deleted = false")
public class StockDocument extends ApprovableEntity {

    public static final int MAX_LINES = 500;
    private static final int POSTING_ERROR_MAX_LENGTH = 500;

    /** unitCost: receipts need one, counts may have one. batches: null when none were given. addedCost: CostChange only, the costs of all of the quantity. */
    public record LineSpec(Item item, BigDecimal quantity, BigDecimal unitCost, List<BatchQuantity> batches, BigDecimal addedCost) {
        public LineSpec(Item item, BigDecimal quantity, BigDecimal unitCost, List<BatchQuantity> batches) { this(item, quantity, unitCost, batches, null); }
    }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private StockDocumentKind kind;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "warehouse_id", nullable = false)
    private UUID warehouseId;

    @Column(name = "warehouse_code", nullable = false, length = 30)
    private String warehouseCode;

    @Column(name = "to_warehouse_id")
    private UUID toWarehouseId;

    @Column(name = "to_warehouse_code", length = 30)
    private String toWarehouseCode;

    /** Set for a transfer whose goods travel, and for its arrivals: where they are kept in between. */
    @Column(name = "transit_warehouse_id")
    private UUID transitWarehouseId;

    @Column(name = "contra_account_code", length = 20)
    private String contraAccountCode;

    /** CostChange: debited for goods that are gone; null: the item's adjustment account. */
    @Column(name = "sold_account_code", length = 20)
    private String soldAccountCode;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "notes", length = 500)
    private String notes;

    /** Value moved (sum of line values, unsigned); set when posted. */
    @Column(name = "total_value", precision = 19, scale = 4)
    private BigDecimal totalValue;

    /** Null when posted without a journal (transfers, counts with no difference). */
    @Column(name = "journal_id")
    private UUID journalId;

    @Column(name = "posted_at")
    private OffsetDateTime postedAt;

    @Column(name = "posting_error", length = 500)
    private String postingError;

    /** Set when another module created it (e.g. "proc:grn:&lt;id&gt;"); unique, so a retry finds it. */
    @Column(name = "source_key", length = 100)
    private String sourceKey;

    /** Customer it went to or supplier it came from, when another module moved the stock: what a recall asks for. */
    @Column(name = "party", length = 200)
    private String party;

    /** The earlier document whose goods come back or go back; for an arrival the transfer. */
    @Column(name = "reverses_id")
    private UUID reversesId;

    @OneToMany(mappedBy = "document", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("id")
    private List<StockDocumentLine> lines = new ArrayList<>();

    protected StockDocument() { }

    /** sendsBack: goods come back or go back; to a supplier is the one issue that takes a unit cost. */
    public static StockDocument create(String number, StockDocumentKind kind, LocalDate date, Warehouse warehouse, Warehouse to, String contraAccount, String reference, String notes,
                                       List<LineSpec> lines, boolean sendsBack) {
        checkWarehouses(kind, warehouse, to);
        var contra = clean(contraAccount);
        if ((kind == StockDocumentKind.Receipt || kind == StockDocumentKind.Issue || kind == StockDocumentKind.CostChange) != (contra != null) || longer(contra, 20)) {
            throw InvErrors.CONTRA_ACCOUNT_REQUIRED.toException();
        }
        if (longer(clean(reference), 50) || longer(clean(notes), 500)) {
            throw InvErrors.REFERENCE_TOO_LONG.toException();
        }
        if (lines.isEmpty() || lines.size() > MAX_LINES || lines.stream().map(l -> l.item().getId()).distinct().count() != lines.size()) {
            throw InvErrors.LINES_REQUIRED.toException();
        }
        var document = new StockDocument();
        document.number = number;
        document.kind = kind;
        document.date = date;
        document.warehouseId = warehouse.getId();
        document.warehouseCode = warehouse.getCode();
        document.toWarehouseId = to == null ? null : to.getId();
        document.toWarehouseCode = to == null ? null : to.getCode();
        document.contraAccountCode = contra;
        document.reference = clean(reference);
        document.notes = clean(notes);
        for (var l : lines) {
            checkLine(kind, l, sendsBack);
            var batches = BatchRules.check(kind, date, l.item().getCode(), l.item().isTracksBatches(), l.quantity(), l.batches(), sendsBack);
            document.lines.add(new StockDocumentLine(document, l.item(), l.quantity(), l.unitCost(), batches, l.addedCost()));
        }
        return document;
    }

    /** Only a transfer. Its goods are kept there until they are received on arrival. */
    public void travelThrough(Warehouse transit) {
        if (kind != StockDocumentKind.Transfer) {
            throw InvErrors.TRAVELS_INVALID.toException();
        }
        transitWarehouseId = transit.getId();
    }

    /** Goods of a transfer come in. They may come in parts, and go back to where they left. left: what no other arrival has, waiting ones included. */
    public static StockDocument arrive(String number, LocalDate date, StockDocument transfer, Warehouse warehouse, String notes, List<OnTheWay> left, List<OnTheWay.Line> lines) {
        if (!transfer.isTravels() || !transfer.isPosted()) {
            throw InvErrors.notTravelling(transfer.number).toException();
        }
        if (!warehouse.getId().equals(transfer.toWarehouseId) && !warehouse.getId().equals(transfer.warehouseId)) {
            throw InvErrors.arrivalWarehouse(transfer.warehouseCode, transfer.toWarehouseCode).toException();
        }
        if (!warehouse.isActive()) {
            throw InvErrors.warehouseInactive(warehouse.getCode()).toException();
        }
        if (date.isBefore(transfer.date)) {
            throw InvErrors.arrivalTooEarly(transfer.number, transfer.date).toException();
        }
        if (longer(clean(notes), 500)) {
            throw InvErrors.REFERENCE_TOO_LONG.toException();
        }
        if (lines.isEmpty() || lines.size() > MAX_LINES || lines.stream().map(OnTheWay.Line::itemCode).distinct().count() != lines.size()) {
            throw InvErrors.LINES_REQUIRED.toException();
        }
        var arrival = new StockDocument();
        arrival.number = number;
        arrival.kind = StockDocumentKind.Arrival;
        arrival.date = date;
        arrival.warehouseId = warehouse.getId();
        arrival.warehouseCode = warehouse.getCode();
        arrival.transitWarehouseId = transfer.transitWarehouseId;
        arrival.reference = transfer.number;
        arrival.notes = clean(notes);
        arrival.reversesId = transfer.getId();
        for (var line : lines) {
            if (line.quantity().signum() < 0 || line.missing().signum() < 0 || line.gone().signum() == 0 || !fits(line.quantity(), 4) || !fits(line.missing(), 4)) {
                throw InvErrors.ARRIVAL_INVALID.toException();
            }
            var from = left.stream().filter(l -> l.itemCode().equals(line.itemCode())).findFirst().orElse(null);
            if (from == null || line.gone().compareTo(from.quantity()) > 0) {
                throw InvErrors.arrivalTooMuch(line.itemCode(), from == null ? BigDecimal.ZERO : from.quantity()).toException();
            }
            arrival.lines.add(new StockDocumentLine(arrival, from, line));
        }
        return arrival;
    }

    private static void checkWarehouses(StockDocumentKind kind, Warehouse warehouse, Warehouse to) {
        if (warehouse.isTransit() || to != null && to.isTransit()) {
            throw InvErrors.warehouseIsTransit(warehouse.isTransit() ? warehouse.getCode() : to.getCode()).toException();
        }
        if (!warehouse.isActive()) {
            throw InvErrors.warehouseInactive(warehouse.getCode()).toException();
        }
        if (kind != StockDocumentKind.Transfer) {
            if (to != null) {
                throw InvErrors.TO_WAREHOUSE_NOT_ALLOWED.toException();
            }
        } else if (to == null || to.getId().equals(warehouse.getId())) {
            throw InvErrors.TRANSFER_WAREHOUSES_INVALID.toException();
        } else if (!to.isActive()) {
            throw InvErrors.warehouseInactive(to.getCode()).toException();
        }
    }

    private static void checkLine(StockDocumentKind kind, LineSpec l, boolean sendsBack) {
        var code = l.item().getCode();
        if (!l.item().isActive()) {
            throw InvErrors.itemInactive(code).toException();
        }
        if (l.quantity().signum() < 0 || l.quantity().signum() == 0 && kind != StockDocumentKind.Count || !fits(l.quantity(), 4)) {
            throw InvErrors.QUANTITY_INVALID.toException();
        }
        if ((kind == StockDocumentKind.CostChange) != (l.addedCost() != null) || l.addedCost() != null && (l.addedCost().signum() < 0 || !fits(l.addedCost(), 4))) {
            throw InvErrors.COST_CHANGE_INVALID.toException();
        }
        if (l.unitCost() == null) {
            if (kind == StockDocumentKind.Receipt) {
                throw InvErrors.unitCostRequired(code).toException();
            }
            return;
        }
        if (kind == StockDocumentKind.Transfer || kind == StockDocumentKind.CostChange || kind == StockDocumentKind.Issue && !sendsBack) {
            throw InvErrors.unitCostNotAllowed(code).toException();
        }
        if (l.unitCost().signum() < 0 || !fits(l.unitCost(), 6)) {
            throw InvErrors.UNIT_COST_INVALID.toException();
        }
    }

    /** Takes over everything but the number and the kind from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(StockDocument copy, Runnable flush) {
        checkCanCorrect();
        if (copy.kind != kind) {
            throw InvErrors.kindFixed(number).toException();
        }
        lines.clear();
        flush.run();
        date = copy.date;
        warehouseId = copy.warehouseId;
        warehouseCode = copy.warehouseCode;
        toWarehouseId = copy.toWarehouseId;
        toWarehouseCode = copy.toWarehouseCode;
        transitWarehouseId = copy.transitWarehouseId;
        contraAccountCode = copy.contraAccountCode;
        reference = copy.reference;
        notes = copy.notes;
        copy.lines.forEach(l -> lines.add(l.of(this)));
        markEdited();
    }

    /** reverses: the document whose goods come back or go back; null for anything else. */
    public void setSource(String key, String otherParty, UUID reverses) {
        sourceKey = key;
        var name = clean(otherParty);
        party = longer(name, 200) ? name.substring(0, 200) : name;
        reversesId = reverses;
    }

    public void setSoldAccount(String code) { soldAccountCode = clean(code); }

    public String getSoldAccountCode() { return soldAccountCode; }

    public String getParty() { return party; }

    public UUID getReversesId() { return reversesId; }

    /** A transfer that is received on arrival. */
    public boolean isTravels() { return kind == StockDocumentKind.Transfer && transitWarehouseId != null; }

    public UUID getTransitWarehouseId() { return transitWarehouseId; }

    /** Where a transfer puts the goods first. */
    UUID transferTarget() { return transitWarehouseId != null ? transitWarehouseId : toWarehouseId; }

    public boolean isPosted() { return postedAt != null; }

    public boolean isReadyToPost() { return isApproved() && !isPosted(); }

    void markPosted(UUID journal, BigDecimal value) {
        journalId = journal;
        totalValue = value;
        postedAt = OffsetDateTime.now(ZoneOffset.UTC);
        postingError = null;
    }

    public void markPostingFailed(String reason) { postingError = reason.length() > POSTING_ERROR_MAX_LENGTH ? reason.substring(0, POSTING_ERROR_MAX_LENGTH) : reason; }

    public List<StockDocumentLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public StockDocumentKind getKind() { return kind; }

    public LocalDate getDate() { return date; }

    public UUID getWarehouseId() { return warehouseId; }

    public String getWarehouseCode() { return warehouseCode; }

    public UUID getToWarehouseId() { return toWarehouseId; }

    public String getToWarehouseCode() { return toWarehouseCode; }

    public String getContraAccountCode() { return contraAccountCode; }

    public String getReference() { return reference; }

    public String getNotes() { return notes; }

    public BigDecimal getTotalValue() { return totalValue; }

    public UUID getJournalId() { return journalId; }

    public OffsetDateTime getPostedAt() { return postedAt; }

    public String getPostingError() { return postingError; }

    public String getSourceKey() { return sourceKey; }
}
