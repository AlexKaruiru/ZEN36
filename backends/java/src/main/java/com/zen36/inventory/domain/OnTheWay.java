package com.zen36.inventory.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;
import static java.math.BigDecimal.ZERO;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.Function;

/** What is left on the way of one item of a transfer, at the value it left with: goods of another transfer never change it. */
public record OnTheWay(UUID itemId, String itemCode, BigDecimal quantity, BigDecimal value, List<BatchQuantity> batches) {

    /** quantity: came in. missing: will not come any more: lost, broken or never loaded. batches: null or empty: what expires first came in, then what expires first is missing. */
    public record Line(String itemCode, BigDecimal quantity, BigDecimal missing, List<Batch> batches) {
        BigDecimal gone() { return quantity.add(missing); }
    }

    public record Batch(String code, LocalDate expiryDate, BigDecimal quantity, BigDecimal missing) {
        BigDecimal gone() { return quantity.add(missing); }
    }

    /** arrivals: those to count. */
    public static List<OnTheWay> of(StockDocument transfer, List<StockDocument> arrivals) {
        return transfer.getLines().stream().map(line -> {
            var gone = arrivals.stream().flatMap(a -> a.getLines().stream()).filter(l -> l.getItemId().equals(line.getItemId())).toList();
            var batches = line.batches().stream()
                .map(b -> new BatchQuantity(b.code(), b.expiryDate(),
                    b.quantity().subtract(sum(gone.stream().flatMap(g -> g.arrived().stream()).filter(g -> g.code().equals(b.code())).toList(), Batch::gone))))
                .filter(b -> b.quantity().signum() > 0).toList();
            return new OnTheWay(line.getItemId(), line.getItemCode(), line.getQuantity().subtract(sum(gone, l -> l.getQuantity().add(l.getMissing()))),
                orZero(line.getValue()).subtract(sum(gone, l -> orZero(l.getValue()))), batches);
        }).toList();
    }

    /** The batches of an arrival line: as given, or worked out. Empty for an item without batches. */
    List<Batch> batchesOf(Line line) {
        if (line.batches() == null || line.batches().isEmpty()) {
            return worked(line);
        }
        var named = line.batches().stream().map(b -> new Batch(code(b.code()), null, b.quantity(), b.missing())).filter(b -> b.quantity().signum() != 0 || b.missing().signum() != 0).toList();
        if (named.stream().map(Batch::code).distinct().count() != named.size() || named.stream().anyMatch(b -> b.quantity().signum() < 0 || b.missing().signum() < 0)
            || sum(named, Batch::quantity).compareTo(line.quantity()) != 0 || sum(named, Batch::missing).compareTo(line.missing()) != 0) {
            throw InvErrors.ARRIVAL_INVALID.toException();
        }
        return named.stream().map(b -> {
            var from = batches.stream().filter(x -> x.code().equals(b.code())).findFirst().orElse(null);
            if (from == null || b.gone().compareTo(from.quantity()) > 0) {
                throw InvErrors.arrivalTooMuch(itemCode + " batch " + b.code(), from == null ? ZERO : from.quantity()).toException();
            }
            return new Batch(b.code(), from.expiryDate(), b.quantity(), b.missing());
        }).toList();
    }

    private List<Batch> worked(Line line) {
        var came = line.quantity();
        var missing = line.missing();
        var worked = new ArrayList<Batch>();
        for (var batch : batches) {
            var one = new Batch(batch.code(), batch.expiryDate(), came.min(batch.quantity()), missing.min(batch.quantity().subtract(came.min(batch.quantity()))));
            came = came.subtract(one.quantity());
            missing = missing.subtract(one.missing());
            if (one.gone().signum() > 0) {
                worked.add(one);
            }
        }
        return worked;
    }

    private static <T> BigDecimal sum(List<T> rows, Function<T, BigDecimal> of) { return rows.stream().map(of).reduce(ZERO, BigDecimal::add); }
}
