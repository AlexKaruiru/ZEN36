package com.zen36.inventory.domain;


import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;

/** What must be true of the batches of one stock document line. */
public final class BatchRules {

    private static final int MAX_PER_LINE = 50;

    private BatchRules() { }

    /**
     * Tidied. Receipts and counts of an item kept in batches must name them; issues and transfers may leave them out, then what expires first goes.
     * Together they are the quantity of the line. returns: goods that come back or go back, which may have expired.
     */
    public static List<BatchQuantity> check(StockDocumentKind kind, LocalDate date, String item, boolean tracksBatches, BigDecimal quantity, List<BatchQuantity> given, boolean returns) {
        if (given == null || given.isEmpty()) {
            if (tracksBatches && (kind == StockDocumentKind.Receipt || kind == StockDocumentKind.Count && quantity.signum() > 0)) {
                throw InvErrors.batchesRequired(item).toException();
            }
            return List.of();
        }
        if (!tracksBatches) {
            throw InvErrors.batchesNotAllowed(item).toException();
        }
        var batches = given.stream().map(b -> new BatchQuantity(code(b.code()), b.expiryDate(), b.quantity())).toList();
        var together = batches.stream().map(BatchQuantity::quantity).reduce(BigDecimal.ZERO, BigDecimal::add);
        if (batches.size() > MAX_PER_LINE || !batches.stream().allMatch(b -> fine(b, kind)) || batches.stream().map(BatchQuantity::code).distinct().count() != batches.size()
            || together.compareTo(quantity) != 0) {
            throw InvErrors.batchesInvalid(item).toException();
        }
        if (kind == StockDocumentKind.Receipt && !returns) {
            batches.stream().filter(b -> b.expiryDate() != null && b.expiryDate().isBefore(date)).findFirst().ifPresent(b -> {
                throw InvErrors.batchAlreadyExpired(item, b.code(), b.expiryDate()).toException();
            });
        }
        return batches;
    }

    /** One batch, one expiry date. When taking stock out, leaving the date out is fine. known: null when the batch is new. */
    public static void checkSameExpiry(StockDocumentKind kind, String item, BatchQuantity given, StockBatch known) {
        var takesOut = kind == StockDocumentKind.Issue || kind == StockDocumentKind.Transfer;
        if (known == null || given.expiryDate() == null && takesOut) {
            return;
        }
        if (!java.util.Objects.equals(known.getExpiryDate(), given.expiryDate())) {
            throw InvErrors.batchExpiryDiffers(item, known.getCode(), known.getExpiryDate()).toException();
        }
    }

    private static boolean fine(BatchQuantity b, StockDocumentKind kind) {
        return !b.code().isEmpty() && b.code().length() <= StockBatch.CODE_MAX_LENGTH && b.code().chars().allMatch(c -> c >= ' ' && c <= '~')
            && (b.quantity().signum() > 0 || b.quantity().signum() == 0 && kind == StockDocumentKind.Count) && fits(b.quantity(), 4);
    }
}
