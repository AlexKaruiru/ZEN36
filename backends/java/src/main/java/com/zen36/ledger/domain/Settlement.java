package com.zen36.ledger.domain;

import java.math.BigDecimal;
import java.util.List;
import java.util.UUID;

/** Shared by receipts (AR) and payments (AP): allocation checks and the base-currency split. */
public final class Settlement {

    private Settlement() { }

    public record Allocation(UUID documentId, BigDecimal amount) { }

    /** An allocated amount and the rate its document was posted at. */
    public record AllocatedDocument(BigDecimal amount, BigDecimal documentRate) { }

    /** difference = cash - control: a gain on a receipt when above 0, a loss on a payment. */
    public record Split(BigDecimal cash, BigDecimal control, BigDecimal difference) { }

    /** Positive amounts in the currency's decimals, one per document, no more than the money itself. */
    static void check(List<Allocation> allocations, BigDecimal amount, int currencyDecimals) {
        if (allocations.stream().anyMatch(a -> a.amount().signum() <= 0 || !Rules.fits(a.amount(), currencyDecimals))
            || allocations.stream().map(Allocation::documentId).distinct().count() != allocations.size()) {
            throw LedgerErrors.ALLOCATIONS_INVALID.toException();
        }
        if (Rules.sum(allocations, Allocation::amount).compareTo(amount) > 0) {
            throw LedgerErrors.ALLOCATIONS_EXCEED_RECEIPT.toException();
        }
    }

    /** Allocated money clears the control account at each document's own rate; the rest at the settlement rate. */
    public static Split split(BigDecimal amount, BigDecimal rate, List<AllocatedDocument> allocated, Currency base) {
        var cash = base.round(amount.multiply(rate));
        var unallocated = amount.subtract(Rules.sum(allocated, AllocatedDocument::amount));
        var control = Rules.sum(allocated, a -> base.round(a.amount().multiply(a.documentRate()))).add(base.round(unallocated.multiply(rate)));
        return new Split(cash, control, cash.subtract(control));
    }
}
