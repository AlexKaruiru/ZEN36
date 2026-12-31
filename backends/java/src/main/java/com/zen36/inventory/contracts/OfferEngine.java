package com.zen36.inventory.contracts;

import com.zen36.inventory.contracts.Offers.LineOffer;
import com.zen36.inventory.contracts.Offers.OfferKind;
import com.zen36.inventory.contracts.Offers.OfferLine;
import com.zen36.inventory.contracts.Offers.OfferRule;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.Comparator;
import java.util.List;
import java.util.TreeMap;

/**
 * What a basket gets. No database and no clock, as the till works it out in the browser too: the cases in contracts/offer-cases.json are run by .NET,
 * Java and the frontend. Each line gets one offer at most, the one that saves most; a set takes its lines only when it saves more than they do by
 * themselves. Equal: the first code.
 */
public final class OfferEngine {

    /** A line of more units is a wholesale order, not a set of offers. */
    private static final BigDecimal MAX_UNITS = BigDecimal.valueOf(10_000);

    private record Unit(int line, BigDecimal price) { }

    private record Share(int line, BigDecimal saving) { }

    private OfferEngine() { }

    /** For each line its offer, or null. */
    public static List<LineOffer> apply(List<OfferRule> offers, List<OfferLine> lines) {
        var sorted = offers.stream().sorted(Comparator.comparing(OfferRule::code)).toList();
        var result = new LineOffer[lines.size()];
        for (var i = 0; i < result.length; i++) {
            result[i] = own(sorted, lines.get(i));
        }
        var own = result.clone();
        var taken = new boolean[lines.size()];
        var sets = new ArrayList<>(sorted.stream().filter(o -> o.kind().isSet()).toList());
        while (!sets.isEmpty()) {
            OfferRule best = null;
            List<Share> shares = List.of();
            var gain = BigDecimal.ZERO;
            for (var offer : sets) {
                var savings = setSavings(offer, lines, taken);
                var more = savings.stream().map(s -> own[s.line()] == null ? s.saving() : s.saving().subtract(own[s.line()].discount())).reduce(BigDecimal.ZERO, BigDecimal::add);
                if (more.compareTo(gain) > 0) {
                    best = offer;
                    shares = savings;
                    gain = more;
                }
            }
            if (best == null) {
                break;
            }
            for (var share : shares) {
                taken[share.line()] = true;
                result[share.line()] = share.saving().signum() > 0 ? new LineOffer(best, share.saving()) : null;
            }
            sets.remove(best);
        }
        return Collections.unmodifiableList(Arrays.asList(result));
    }

    private static LineOffer own(List<OfferRule> offers, OfferLine line) {
        LineOffer best = null;
        for (var offer : offers) {
            var saving = ownSaving(offer, line);
            if (saving.signum() > 0 && (best == null || saving.compareTo(best.discount()) > 0)) {
                best = new LineOffer(offer, saving);
            }
        }
        return best;
    }

    private static boolean isFor(OfferRule o, OfferLine l) {
        return o.items().isEmpty() && o.groups().isEmpty() || o.items().contains(l.itemCode()) || l.groupCode() != null && o.groups().contains(l.groupCode());
    }

    private static BigDecimal cents(BigDecimal amount) { return amount.setScale(2, RoundingMode.HALF_UP); }

    private static BigDecimal percent(BigDecimal amount, BigDecimal percent) { return cents(amount.multiply(percent).movePointLeft(2)); }

    private static int orOne(Integer count) { return count == null ? 1 : count; }

    /** What a line saves by itself. */
    private static BigDecimal ownSaving(OfferRule o, OfferLine l) {
        if (o.kind().isSet() || !isFor(o, l) || o.quantity() != null && l.quantity().compareTo(BigDecimal.valueOf(o.quantity())) < 0) {
            return BigDecimal.ZERO;
        }
        if (o.kind() == OfferKind.PercentOff) {
            return percent(cents(l.quantity().multiply(l.unitPrice())), o.value());
        }
        return l.isPack() ? BigDecimal.ZERO : cents(l.quantity().multiply(o.value().min(l.unitPrice())));
    }

    /** The lines with units in a set, and the part of the saving each gets by the value of those units. */
    private static List<Share> setSavings(OfferRule o, List<OfferLine> lines, boolean[] taken) {
        var units = new ArrayList<Unit>();
        for (var i = 0; i < lines.size(); i++) {
            var l = lines.get(i);
            if (!taken[i] && !l.isPack() && isFor(o, l) && l.quantity().stripTrailingZeros().scale() <= 0 && l.quantity().compareTo(MAX_UNITS) <= 0) {
                units.addAll(Collections.nCopies(l.quantity().intValueExact(), new Unit(i, l.unitPrice())));
            }
        }
        units.sort(Comparator.comparing(Unit::price).reversed()); // equal prices stay in the order of the lines
        var buy = orOne(o.quantity());
        var size = buy + (o.kind() == OfferKind.BuyGet ? orOne(o.freeQuantity()) : 0);
        var values = new TreeMap<Integer, BigDecimal>();
        var saved = BigDecimal.ZERO;
        for (var start = 0; start + size <= units.size(); start += size) {
            var set = units.subList(start, start + size);
            var saving = o.kind() == OfferKind.SetPrice
                ? set.stream().map(Unit::price).reduce(BigDecimal.ZERO, BigDecimal::add).subtract(o.value())
                : set.stream().skip(buy).map(u -> percent(u.price(), o.value())).reduce(BigDecimal.ZERO, BigDecimal::add);
            if (saving.signum() <= 0) {
                break; // the next ones are cheaper still
            }
            saved = saved.add(saving);
            set.forEach(u -> values.merge(u.line(), u.price(), BigDecimal::add));
        }
        var total = values.values().stream().reduce(BigDecimal.ZERO, BigDecimal::add);
        var before = BigDecimal.ZERO;
        var given = BigDecimal.ZERO;
        var shares = new ArrayList<Share>();
        for (var value : values.entrySet()) {
            before = before.add(value.getValue());
            var until = saved.multiply(before).divide(total, 2, RoundingMode.HALF_UP); // of all lines so far: the parts add up to the cent
            shares.add(new Share(value.getKey(), until.subtract(given)));
            given = until;
        }
        return shares;
    }
}
