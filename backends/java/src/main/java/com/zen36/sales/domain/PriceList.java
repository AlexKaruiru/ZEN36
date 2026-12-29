package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.plain;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.regex.Pattern;
import java.util.stream.Collectors;

/**
 * Prices of items in one currency, before tax. The default list of a currency is for everybody; a customer can have a list of their own
 * ({@link CustomerTerms}), where the default one fills what it does not have. It only proposes: an order keeps the price it was made with.
 */
@Entity
@Table(name = "price_lists", schema = "sales")
public class PriceList extends AuditableEntity {

    public static final int MAX_CHANGES = 2000;
    private static final Pattern CODE = Pattern.compile("[A-Z0-9_-]{1,20}");

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    /** At most one active list of a currency. */
    @Column(name = "is_default", nullable = false)
    private boolean isDefault;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private List<ListPrice> prices = new ArrayList<>();

    protected PriceList() { }

    public static PriceList create(String code, String name, String currencyCode) {
        var list = new PriceList();
        list.code = Checks.code(code);
        list.currencyCode = Checks.code(currencyCode);
        if (!CODE.matcher(list.code).matches() || list.currencyCode.length() != 3) {
            throw SalesErrors.PRICE_LIST_INVALID.toException();
        }
        list.update(name, true);
        return list;
    }

    public void update(String name, boolean active) {
        if (unfit(name, 100)) {
            throw SalesErrors.PRICE_LIST_INVALID.toException();
        }
        this.name = name.trim();
        isActive = active;
        isDefault &= active;
    }

    public void setDefault(boolean wanted) { isDefault = wanted && isActive; }

    /** A price from a day on, for a quantity and more. The same item, quantity and day again: corrected. */
    public void setPrice(String itemCode, BigDecimal minQuantity, LocalDate effectiveFrom, BigDecimal unitPrice) {
        if (minQuantity.signum() < 0 || !fits(minQuantity, 4) || unitPrice.signum() < 0 || !fits(unitPrice, 6)) {
            throw SalesErrors.priceInvalid(itemCode).toException();
        }
        prices.stream().filter(p -> p.getItemCode().equals(itemCode) && p.getMinQuantity().compareTo(minQuantity) == 0 && p.getEffectiveFrom().equals(effectiveFrom)).findFirst()
            .ifPresentOrElse(p -> p.correct(unitPrice), () -> prices.add(new ListPrice(this, itemCode, minQuantity, effectiveFrom, unitPrice)));
    }

    public boolean removePrice(UUID priceId) { return prices.removeIf(p -> p.getId().equals(priceId)); }

    /** The prices in force on a day: for each item and quantity the one that started last. */
    public List<ListPrice> on(LocalDate date) {
        return List.copyOf(prices.stream().filter(p -> !p.getEffectiveFrom().isAfter(date))
            .collect(Collectors.toMap(p -> p.getItemCode() + " " + plain(p.getMinQuantity()), p -> p, (a, b) -> a.getEffectiveFrom().isAfter(b.getEffectiveFrom()) ? a : b)).values());
    }

    public List<ListPrice> getPrices() { return prices; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getCurrencyCode() { return currencyCode; }

    public boolean isDefault() { return isDefault; }

    public boolean isActive() { return isActive; }
}
