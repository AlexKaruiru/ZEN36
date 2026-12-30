package com.zen36.sales.domain;

import java.math.BigDecimal;
import java.util.Locale;
import java.util.stream.Collectors;
import java.util.stream.Stream;

/**
 * What a customer owes and would owe with an order, in the customer's currency, tax included, against what the company allows.
 *
 * @param limit most the customer may owe; null: no limit
 * @param owes unpaid invoices, those waiting for approval included
 * @param otherOrders approved orders that are not invoiced yet
 * @param thisOrder what of this order is not invoiced yet
 * @param overdue of what is owed, past its due date
 * @param daysLate of the oldest unpaid invoice; 0: nothing is late
 * @param daysAllowed from more days than this, no new order without an exception
 */
public record CustomerStanding(BigDecimal limit, BigDecimal owes, BigDecimal otherOrders, BigDecimal thisOrder, BigDecimal overdue, int daysLate, int daysAllowed) {

    public BigDecimal wouldOwe() { return owes.add(otherOrders).add(thisOrder); }

    public boolean overLimit() { return limit != null && wouldOwe().compareTo(limit) > 0; }

    public boolean tooLate() { return daysLate > daysAllowed; }

    public boolean isGood() { return !overLimit() && !tooLate(); }

    /** Why someone has to allow it, for the refusal and to keep on the order. */
    public String reason() {
        return Stream.of(
            overLimit() ? String.format(Locale.ROOT, "Would owe %,.2f, at most %,.2f is allowed.", wouldOwe(), limit) : "",
            tooLate() ? String.format(Locale.ROOT, "The oldest unpaid invoice is %d days late, %,.2f in all.", daysLate, overdue) : "")
            .filter(s -> !s.isEmpty()).collect(Collectors.joining(" "));
    }
}
