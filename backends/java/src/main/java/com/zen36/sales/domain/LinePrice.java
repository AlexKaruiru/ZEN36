package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import java.math.BigDecimal;
import java.math.RoundingMode;

/**
 * A checked line of a quote or order, and its price. The discount is taken off the unit price (6 decimals), so everything after the order (delivery,
 * invoice, return, credit note) works with one price.
 */
public record LinePrice(String itemCode, String incomeAccountCode, String description, BigDecimal quantity, BigDecimal basePrice, BigDecimal discountPercent, BigDecimal unitPrice,
                        BigDecimal agreedPrice, String taxCode, BigDecimal net, OfferPrice offer) {

    private static final BigDecimal HUNDRED = new BigDecimal(100);

    /**
     * As it was entered. itemCode: a stock line, issued from inventory on delivery; null for a service. price: before the discount. agreedPrice: what the
     * customer pays by price list and terms; null when no price is kept for it.
     */
    public record Input(String itemCode, String incomeAccountCode, String description, BigDecimal quantity, BigDecimal price, String taxCode, BigDecimal discountPercent,
                        BigDecimal agreedPrice, OfferPrice offer) {

        public Input with(OfferPrice found) { return new Input(itemCode, incomeAccountCode, description, quantity, price, taxCode, discountPercent, agreedPrice, found); }

        /** At the price the customer normally pays, nothing special agreed for this sale. */
        public boolean isUsualPrice() { return agreedPrice != null && after(price, discountPercent).compareTo(agreedPrice) == 0; }
    }

    /** An offer to customers that comes off. unitPrice: what is paid for one with it, before tax. */
    public record OfferPrice(String code, String name, BigDecimal unitPrice) { }

    static LinePrice check(Input in, int lineNo, int decimals) {
        var item = clean(code(in.itemCode()));
        if (longer(item, 30) || unfit(in.incomeAccountCode(), 20) || unfit(in.description(), 200) || in.quantity().signum() <= 0 || !fits(in.quantity(), 4)
            || in.price().signum() < 0 || !fits(in.price(), 6) || longer(clean(in.taxCode()), 20)) {
            throw SalesErrors.lineInvalid(lineNo).toException();
        }
        checkDiscount(in.discountPercent());
        var price = in.offer() != null ? in.offer().unitPrice() : after(in.price(), in.discountPercent());
        return new LinePrice(item, in.incomeAccountCode().trim(), in.description().trim(), in.quantity(), in.price(), in.discountPercent(), price, in.agreedPrice(),
            clean(code(in.taxCode())), in.quantity().multiply(price).setScale(decimals, RoundingMode.HALF_UP), in.offer());
    }

    static void checkDiscount(BigDecimal percent) {
        if (percent.signum() < 0 || percent.compareTo(HUNDRED) > 0 || !fits(percent, 2)) {
            throw SalesErrors.DISCOUNT_INVALID.toException();
        }
    }

    static BigDecimal after(BigDecimal price, BigDecimal discountPercent) { return price.multiply(HUNDRED.subtract(discountPercent)).movePointLeft(2).setScale(6, RoundingMode.HALF_UP); }
}
