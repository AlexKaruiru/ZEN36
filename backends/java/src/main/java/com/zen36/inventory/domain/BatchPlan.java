package com.zen36.inventory.domain;


import static java.math.BigDecimal.ZERO;

import com.zen36.inventory.domain.StockPlan.ItemAccounts;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.Consumer;

/**
 * Which batches a stock document moves, beside {@link StockPlan}, which works out quantities and values: batches never change what stock is worth.
 * Changes nothing until {@link #apply}.
 */
public final class BatchPlan {

    private record Key(UUID item, String code) { }

    private record Place(UUID batch, UUID warehouse) { }

    private record Move(StockBatch batch, UUID warehouse, BigDecimal quantity) { }

    private record Taken(StockDocumentLine line, BatchQuantity batch) { }

    private final StockDocument document;
    private final Map<Key, StockBatch> batches = new HashMap<>();
    private final Map<Place, BatchBalance> balances = new HashMap<>();
    private final List<StockBatch> opened = new ArrayList<>();
    private final List<Move> moves = new ArrayList<>();
    private final List<Taken> taken = new ArrayList<>();

    /** known: batches of these items, those named in the document and those with stock in its warehouses. */
    public BatchPlan(StockDocument document, Map<UUID, ItemAccounts> items, Collection<StockBatch> known, Collection<BatchBalance> held) {
        this.document = document;
        known.forEach(b -> batches.put(new Key(b.getItemId(), b.getCode()), b));
        held.forEach(b -> balances.put(new Place(b.getBatchId(), b.getWarehouseId()), b));
        for (var line : document.getLines()) {
            var item = items.get(line.getItemId());
            if (document.getKind() == StockDocumentKind.Arrival) {
                arrive(line, item);
                continue;
            }
            // Again: the item may have been switched to batches, or back, since the document was entered.
            var given = BatchRules.check(document.getKind(), document.getDate(), item.code(), item.tracksBatches(), line.getQuantity(), line.batches(), document.getReversesId() != null);
            if (item.tracksBatches() && document.getKind() != StockDocumentKind.CostChange) {
                given.forEach(b -> BatchRules.checkSameExpiry(document.getKind(), item.code(), b, batches.get(new Key(item.id(), b.code()))));
                switch (document.getKind()) {
                    case Receipt -> given.forEach(b -> moves.add(new Move(batch(item, b), document.getWarehouseId(), b.quantity())));
                    case Count -> count(item, given);
                    case Issue, Transfer -> take(line, item, given);
                    case CostChange, Arrival -> { }
                }
            }
        }
    }

    /** Call only after the ledger accepted, together with the stock plan. */
    public void apply(Consumer<Object> save) {
        opened.forEach(save);
        for (var move : moves) {
            balances.computeIfAbsent(new Place(move.batch().getId(), move.warehouse()), p -> {
                var balance = new BatchBalance(move.batch(), move.warehouse());
                save.accept(balance);
                return balance;
            }).move(move.quantity());
            save.accept(new BatchMove(document, move.batch(), move.warehouse(), move.quantity()));
        }
        taken.forEach(t -> t.line().addBatch(t.batch()));
    }

    private void count(ItemAccounts item, List<BatchQuantity> given) {
        var counted = new HashMap<UUID, BigDecimal>();
        given.forEach(b -> counted.put(batch(item, b).getId(), b.quantity()));
        ofItem(item).sorted(Comparator.comparing(StockBatch::getCode)).forEach(batch -> {
            var difference = counted.getOrDefault(batch.getId(), ZERO).subtract(held(batch)); // not found: none left
            if (difference.signum() != 0) {
                moves.add(new Move(batch, document.getWarehouseId(), difference));
            }
        });
    }

    private void arrive(StockDocumentLine line, ItemAccounts item) {
        for (var one : line.arrived()) {
            var batch = batches.get(new Key(item.id(), one.code()));
            var balance = batch == null ? null : balances.get(new Place(batch.getId(), document.getTransitWarehouseId()));
            var held = balance == null ? ZERO : balance.getQuantity();
            if (held.compareTo(one.gone()) < 0) {
                throw InvErrors.arrivalTooMuch(item.code() + " batch " + one.code(), held).toException();
            }
            moves.add(new Move(batch, document.getTransitWarehouseId(), one.gone().negate()));
            if (one.quantity().signum() > 0) {
                moves.add(new Move(batch, document.getWarehouseId(), one.quantity()));
            }
        }
    }

    private void take(StockDocumentLine line, ItemAccounts item, List<BatchQuantity> given) {
        if (given.isEmpty()) {
            takeFirstExpired(line, item);
            return;
        }
        for (var one : given) {
            var batch = batches.get(new Key(item.id(), one.code()));
            var held = batch == null ? ZERO : held(batch);
            if (held.compareTo(one.quantity()) < 0) {
                throw InvErrors.batchShort(item.code(), one.code(), document.getWarehouseCode(), held, one.quantity()).toException();
            }
            out(batch, one.quantity());
        }
    }

    private void takeFirstExpired(StockDocumentLine line, ItemAccounts item) {
        var usable = ofItem(item).filter(b -> held(b).signum() > 0 && !b.expiredOn(document.getDate())).map(b -> b.of(held(b))).sorted(BatchQuantity.FIRST_EXPIRED).toList();
        var inDate = usable.stream().map(BatchQuantity::quantity).reduce(ZERO, BigDecimal::add);
        var left = line.getQuantity();
        if (inDate.compareTo(left) < 0) {
            throw InvErrors.restExpired(item.code(), document.getWarehouseCode(), inDate, left).toException();
        }
        for (var one : usable) {
            if (left.signum() == 0) {
                return;
            }
            var some = new BatchQuantity(one.code(), one.expiryDate(), left.min(one.quantity()));
            left = left.subtract(some.quantity());
            out(batches.get(new Key(item.id(), one.code())), some.quantity());
            taken.add(new Taken(line, some));
        }
    }

    private void out(StockBatch batch, BigDecimal quantity) {
        moves.add(new Move(batch, document.getWarehouseId(), quantity.negate()));
        if (document.transferTarget() != null) {
            moves.add(new Move(batch, document.transferTarget(), quantity));
        }
    }

    private java.util.stream.Stream<StockBatch> ofItem(ItemAccounts item) { return batches.values().stream().filter(b -> b.getItemId().equals(item.id())); }

    private BigDecimal held(StockBatch batch) {
        var balance = balances.get(new Place(batch.getId(), document.getWarehouseId()));
        return balance == null ? ZERO : balance.getQuantity();
    }

    private StockBatch batch(ItemAccounts item, BatchQuantity given) {
        return batches.computeIfAbsent(new Key(item.id(), given.code()), k -> {
            var batch = new StockBatch(item.id(), given.code(), given.expiryDate());
            opened.add(batch);
            return batch;
        });
    }
}
