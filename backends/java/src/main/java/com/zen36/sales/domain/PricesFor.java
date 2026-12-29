package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.code;

import java.math.BigDecimal;
import java.util.Comparator;
import java.util.List;

/** The prices for one customer (or anybody) on a day. list: the customer's own, else the default one; null when there is none. */
public record PricesFor(PriceList list, BigDecimal discountPercent, List<ListPrice> prices) {

    /** What is paid for this many, the customer's discount taken off; null when no price is kept. */
    public BigDecimal agreed(String itemCode, BigDecimal quantity) {
        return prices.stream().filter(p -> p.getItemCode().equals(code(itemCode)) && p.getMinQuantity().compareTo(quantity) <= 0).max(Comparator.comparing(ListPrice::getMinQuantity))
            .map(p -> LinePrice.after(p.getUnitPrice(), discountPercent)).orElse(null);
    }
}
