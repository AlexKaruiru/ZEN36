package com.zen36.inventory.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalTime;
import java.util.List;

/** The offers of the shop, for modules that sell (IOffers in .NET). What a basket gets: {@link OfferEngine}. */
public interface Offers {

    /** Approved offers that run on this day of the week, with the hours in which they do. */
    List<OfferOfDay> on(LocalDate day);

    /** from: null from the start of the day. to: until just before this time; null: the whole day. */
    record OfferOfDay(OfferRule rule, LocalTime from, LocalTime to) {
        public boolean runsAt(LocalTime time) { return (from == null || !time.isBefore(from)) && (to == null || time.isBefore(to)); }
    }

    enum OfferKind {
        /** Value percent off each line, packs too. */
        PercentOff,
        /** Value off each unit. */
        AmountOff,
        /** Quantity units, of the same or different items, for value together. */
        SetPrice,
        /** For every quantity units, freeQuantity more at value percent off (100: free): the cheapest ones. */
        BuyGet;

        public boolean isSet() { return this == SetPrice || this == BuyGet; }
    }

    /** value: money is with tax, as shelf prices are. quantity: percent and amount off: from this many on the line; null: any. items, groups: what it is for; both empty: everything. */
    record OfferRule(String code, String name, OfferKind kind, BigDecimal value, Integer quantity, Integer freeQuantity, List<String> items, List<String> groups) { }

    /** isPack: packs have a price of their own: only a percentage comes off. */
    record OfferLine(String itemCode, String groupCode, BigDecimal quantity, BigDecimal unitPrice, boolean isPack) { }

    record LineOffer(OfferRule offer, BigDecimal discount) { }
}
