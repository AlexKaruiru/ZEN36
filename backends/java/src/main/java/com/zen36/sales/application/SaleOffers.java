package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.InventoryCatalog.SellingInfo;
import com.zen36.inventory.contracts.OfferEngine;
import com.zen36.inventory.contracts.Offers;
import com.zen36.inventory.contracts.Offers.LineOffer;
import com.zen36.inventory.contracts.Offers.OfferLine;
import com.zen36.inventory.contracts.Offers.OfferRule;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.ledger.contracts.TaxCalculator.TaxCodeInfo;
import com.zen36.sales.domain.LinePrice;
import com.zen36.sales.domain.SalesQuote;
import com.zen36.sales.domain.SalesQuoteLine;
import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.IdentityHashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;

/**
 * The offers of the shop on quotes and orders. Offers are with tax and in the base currency, prices here are before tax: what an offer takes off is
 * turned into a lower unit price, so delivery, invoice and return still work with one price.
 */
// Not yet: packs, offers in another currency.
@Component
class SaleOffers {

    private final Offers offers;
    private final InventoryCatalog catalog;
    private final TaxCalculator taxes;
    private final ExchangeRates rates;

    SaleOffers(Offers offers, InventoryCatalog catalog, TaxCalculator taxes, ExchangeRates rates) {
        this.offers = offers;
        this.catalog = catalog;
        this.taxes = taxes;
        this.rates = rates;
    }

    /** Those of a day, with the items of their groups. Offers for some hours are for the shop only. */
    List<OfferRule> on(String currency, LocalDate day) {
        if (!Objects.equals(rates.baseCurrency(), currency)) {
            return List.of();
        }
        var rules = offers.on(day).stream().filter(o -> o.from() == null && o.to() == null).map(Offers.OfferOfDay::rule).sorted(Comparator.comparing(OfferRule::code)).toList();
        if (rules.stream().allMatch(r -> r.groups().isEmpty())) {
            return rules;
        }
        var selling = catalog.selling(null);
        return rules.stream().map(r -> r.groups().isEmpty() ? r : withItemsOfGroups(r, selling))
            .filter(Objects::nonNull).toList();
    }

    /** Null when its groups have no items: that is not everything. */
    private static OfferRule withItemsOfGroups(OfferRule r, List<SellingInfo> selling) {
        var ofGroups = selling.stream().filter(i -> i.groupCode() != null && r.groups().contains(i.groupCode())).map(SellingInfo::itemCode);
        var items = Stream.concat(r.items().stream(), ofGroups).distinct().sorted().toList();
        return items.isEmpty() ? null : new OfferRule(r.code(), r.name(), r.kind(), r.value(), r.quantity(), r.freeQuantity(), items, List.of());
    }

    /** The offers of the day, for lines at the price the customer normally pays: a price that was agreed for this sale gets none on top. */
    List<LinePrice.Input> takeOff(List<LinePrice.Input> lines, String currency, LocalDate day) {
        var rules = on(currency, day);
        if (rules.isEmpty()) {
            return lines;
        }
        var rateOf = taxes.usable().stream().collect(Collectors.toMap(TaxCodeInfo::code, TaxCodeInfo::rate));
        var open = lines.stream().filter(l -> clean(l.itemCode()) != null && l.isUsualPrice()).toList();
        var applied = OfferEngine.apply(rules, open.stream().map(l -> new OfferLine(code(l.itemCode()), null, l.quantity(),
            l.agreedPrice().multiply(withTax(l, rateOf)).setScale(2, RoundingMode.HALF_UP), false)).toList());
        var found = new IdentityHashMap<LinePrice.Input, LineOffer>();
        for (var i = 0; i < open.size(); i++) {
            found.put(open.get(i), applied.get(i));
        }
        return lines.stream().map(l -> {
            var offer = found.get(l);
            if (offer == null) {
                return l;
            }
            var less = offer.discount().divide(l.quantity(), MathContext.DECIMAL128).divide(withTax(l, rateOf), MathContext.DECIMAL128);
            var price = l.agreedPrice().subtract(less).setScale(6, RoundingMode.HALF_UP).max(BigDecimal.ZERO);
            return l.with(new LinePrice.OfferPrice(offer.offer().code(), offer.offer().name(), price));
        }).toList();
    }

    /** What was quoted stays, also when the offer has ended since: for the same item, quantity and price. */
    static List<LinePrice.Input> asQuoted(List<LinePrice.Input> lines, SalesQuote quote) {
        var quoted = new ArrayList<>(quote.getLines().stream().filter(l -> l.getOfferCode() != null).toList());
        return lines.stream().map(l -> {
            var same = quoted.stream().filter(q -> isSame(q, l)).findFirst().orElse(null);
            if (same == null) {
                return l;
            }
            quoted.remove(same);
            return l.with(new LinePrice.OfferPrice(same.getOfferCode(), same.getOfferName(), same.getUnitPrice()));
        }).toList();
    }

    private static boolean isSame(SalesQuoteLine q, LinePrice.Input l) {
        return Objects.equals(q.getItemCode(), clean(code(l.itemCode()))) && q.getQuantity().compareTo(l.quantity()) == 0 && q.getBasePrice().compareTo(l.price()) == 0
            && q.getDiscountPercent().compareTo(l.discountPercent()) == 0;
    }

    private static BigDecimal withTax(LinePrice.Input l, Map<String, BigDecimal> rateOf) {
        return BigDecimal.ONE.add(rateOf.getOrDefault(code(l.taxCode()), BigDecimal.ZERO).movePointLeft(2));
    }
}
