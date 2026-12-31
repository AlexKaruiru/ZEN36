package com.zen36.inventory.domain;


import static java.math.BigDecimal.ZERO;

import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.UUID;
import java.util.function.Consumer;

/**
 * Works out what posting a stock document does (stock changes, line values, journal) without changing anything, so nothing moves unless the
 * ledger accepts the journal. Weighted average cost per item per warehouse.
 */
public final class StockPlan {

    /** The item as it is in the database now. */
    public record ItemAccounts(UUID id, String code, String inventoryAccount, String adjustmentAccount, boolean tracksBatches) { }

    /** Whose balance. */
    public record Place(UUID item, UUID warehouse) { }

    public record JournalLine(String account, BigDecimal debit, BigDecimal credit) { }

    /** Both signed. */
    private record Change(Place place, BigDecimal quantity, BigDecimal value) { }

    /** quantityChange is signed, value is not. */
    private record Posted(BigDecimal quantityChange, BigDecimal value) { }

    private final StockDocument document;
    private final Map<Place, StockBalance> balances;
    private final int decimals;
    private final List<Change> changes = new ArrayList<>();
    private final Map<UUID, Posted> lines = new HashMap<>();
    /** Net per account: positive is a debit. */
    private final Map<String, BigDecimal> accounts = new TreeMap<>();

    /** balances: of these items in the document's warehouses; new ones are added to it when the plan is applied. onTheWay: for an arrival, what is there to come in. */
    public StockPlan(StockDocument document, Map<UUID, ItemAccounts> items, Map<Place, StockBalance> balances, int decimals, List<OnTheWay> onTheWay) {
        this.document = document;
        this.balances = balances;
        this.decimals = decimals;
        for (var line : document.getLines()) {
            var item = items.get(line.getItemId());
            if (item == null) {
                throw InvErrors.itemIdNotFound(line.getItemId()).toException();
            }
            var held = heldAt(item, document.getWarehouseId(), document.getWarehouseCode());
            switch (document.getKind()) {
                case Receipt -> receive(line, item);
                case Issue -> issue(line, item, held);
                case Transfer -> transfer(line, item, held);
                case Count -> count(line, item, held);
                case CostChange -> addCost(line, item, held);
                case Arrival -> arrive(line, item, onTheWay.stream().filter(l -> l.itemId().equals(item.id())).findFirst().orElse(null));
            }
        }
    }

    public BigDecimal totalValue() { return lines.values().stream().map(Posted::value).reduce(ZERO, BigDecimal::add); }

    /** Debits first, by account; accounts that net to zero are left out. */
    public List<JournalLine> journalLines() {
        var journal = new ArrayList<JournalLine>();
        accounts.forEach((account, net) -> {
            if (net.signum() > 0) {
                journal.add(new JournalLine(account, net, ZERO));
            }
        });
        accounts.forEach((account, net) -> {
            if (net.signum() < 0) {
                journal.add(new JournalLine(account, ZERO, net.negate()));
            }
        });
        return journal;
    }

    /** Moves the stock, writes the stock card and marks the document posted. Call only after the ledger accepted. save: for new balances and stock card rows. */
    public void apply(UUID journalId, Consumer<Object> save) {
        for (var change : changes) {
            var balance = balances.computeIfAbsent(change.place(), place -> {
                var opened = new StockBalance(place.item(), place.warehouse());
                save.accept(opened);
                return opened;
            });
            balance.apply(document.getDate(), change.quantity(), change.value());
            save.accept(new StockMove(document, change.quantity(), change.value(), balance));
        }
        document.getLines().forEach(line -> line.setPosted(lines.get(line.getId()).quantityChange(), lines.get(line.getId()).value()));
        document.markPosted(journalId, totalValue());
    }

    private void receive(StockDocumentLine line, ItemAccounts item) {
        var value = round(line.getQuantity().multiply(line.getUnitCost()));
        move(line, item, line.getQuantity(), value);
        post(item.inventoryAccount(), value);
        post(document.getContraAccountCode(), value.negate());
    }

    private void issue(StockDocumentLine line, ItemAccounts item, StockBalance held) {
        var value = outValue(item, held, line.getQuantity());
        move(line, item, line.getQuantity().negate(), value);
        // Sent back to a supplier: they owe what they charged; what average cost differs from it is a gain or loss on the item.
        var charged = line.getUnitCost() == null ? value : round(line.getQuantity().multiply(line.getUnitCost()));
        post(document.getContraAccountCode(), charged);
        post(item.adjustmentAccount(), value.subtract(charged));
        post(item.inventoryAccount(), value.negate());
    }

    private void transfer(StockDocumentLine line, ItemAccounts item, StockBalance held) {
        if (!document.isTravels()) {
            heldAt(item, document.getToWarehouseId(), document.getToWarehouseCode()); // for its date
        }
        var value = outValue(item, held, line.getQuantity());
        move(line, item, line.getQuantity().negate(), value);
        changes.add(new Change(new Place(item.id(), document.transferTarget()), line.getQuantity(), value));
    }

    private void arrive(StockDocumentLine line, ItemAccounts item, OnTheWay left) {
        var gone = line.getQuantity().add(line.getMissing());
        if (left == null || gone.compareTo(left.quantity()) > 0) { // another arrival was posted since
            throw InvErrors.arrivalTooMuch(item.code(), left == null ? ZERO : left.quantity()).toException();
        }
        var value = share(left.value(), gone, left.quantity());
        var lost = share(value, line.getMissing(), gone);
        lines.put(line.getId(), new Posted(line.getQuantity(), value));
        changes.add(new Change(new Place(item.id(), document.getTransitWarehouseId()), gone.negate(), value.negate()));
        if (line.getQuantity().signum() > 0) {
            changes.add(new Change(new Place(item.id(), document.getWarehouseId()), line.getQuantity(), value.subtract(lost)));
        }
        post(item.adjustmentAccount(), lost);
        post(item.inventoryAccount(), lost.negate());
    }

    private void count(StockDocumentLine line, ItemAccounts item, StockBalance held) {
        var difference = line.getQuantity().subtract(held.getQuantity());
        if (difference.signum() == 0) {
            lines.put(line.getId(), new Posted(ZERO, ZERO));
        } else if (difference.signum() < 0) {
            var value = outValue(item, held, difference.negate());
            move(line, item, difference, value);
            post(item.adjustmentAccount(), value);
            post(item.inventoryAccount(), value.negate());
        } else {
            if (line.getUnitCost() == null && held.getQuantity().signum() == 0) {
                throw InvErrors.countCostUnknown(item.code(), document.getWarehouseCode()).toException();
            }
            var cost = line.getUnitCost() != null ? line.getUnitCost() : held.getValue().divide(held.getQuantity(), MathContext.DECIMAL128);
            var value = round(difference.multiply(cost));
            move(line, item, difference, value);
            post(item.inventoryAccount(), value);
            post(item.adjustmentAccount(), value.negate());
        }
    }

    /** What is still here takes its part of the costs; the rest was for goods that are gone. */
    private void addCost(StockDocumentLine line, ItemAccounts item, StockBalance held) {
        var cost = line.getAddedCost();
        var value = held.getQuantity().compareTo(line.getQuantity()) >= 0 ? cost : round(cost.multiply(held.getQuantity()).divide(line.getQuantity(), MathContext.DECIMAL128));
        lines.put(line.getId(), new Posted(ZERO, value));
        if (value.signum() != 0) {
            changes.add(new Change(new Place(item.id(), document.getWarehouseId()), ZERO, value));
        }
        post(item.inventoryAccount(), value);
        post(document.getSoldAccountCode() != null ? document.getSoldAccountCode() : item.adjustmentAccount(), cost.subtract(value));
        post(document.getContraAccountCode(), cost.negate());
    }

    /** Nothing held yet: an empty balance that is not saved. */
    private StockBalance heldAt(ItemAccounts item, UUID warehouse, String warehouseCode) {
        var held = balances.get(new Place(item.id(), warehouse));
        if (held == null) {
            return new StockBalance(item.id(), warehouse);
        }
        LocalDate last = held.getLastMoveDate();
        // Costs may be dated before the last movement: no quantity moves, and the bills of a shipment come late.
        if (document.getKind() != StockDocumentKind.CostChange && last != null && last.isAfter(document.getDate())) {
            throw InvErrors.backDated(item.code(), warehouseCode, last).toException();
        }
        return held;
    }

    private BigDecimal outValue(ItemAccounts item, StockBalance held, BigDecimal quantity) {
        if (held.getQuantity().compareTo(quantity) < 0) {
            throw InvErrors.insufficientStock(item.code(), document.getWarehouseCode(), held.getQuantity(), quantity).toException();
        }
        return share(held.getValue(), quantity, held.getQuantity());
    }

    /** Taking everything takes all the value, so no rounding crumbs are left behind. */
    private BigDecimal share(BigDecimal value, BigDecimal part, BigDecimal whole) {
        return part.compareTo(whole) == 0 ? value : value.min(round(value.multiply(part).divide(whole, MathContext.DECIMAL128)));
    }

    private BigDecimal round(BigDecimal amount) { return amount.setScale(decimals, RoundingMode.HALF_UP); }

    private void move(StockDocumentLine line, ItemAccounts item, BigDecimal quantity, BigDecimal value) {
        changes.add(new Change(new Place(item.id(), document.getWarehouseId()), quantity, quantity.signum() < 0 ? value.negate() : value));
        lines.put(line.getId(), new Posted(quantity, value));
    }

    private void post(String account, BigDecimal amount) { accounts.merge(account, amount, BigDecimal::add); }
}
