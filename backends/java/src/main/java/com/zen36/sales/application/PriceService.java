package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.inventory.contracts.InventoryCatalog.ItemInfo;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.sales.application.SalesDtos.*;
import com.zen36.sales.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Price lists, what was agreed with a customer, and the prices to propose. */
// Not yet: prices for services (no item), prices per unit of measure, prices with tax (point of sale), approval of price changes.
@Service
@Transactional
public class PriceService {

    private final Store store;
    private final Receivables receivables;
    private final InventoryCatalog catalog;
    private final ExchangeRates rates;
    private final SaleOffers offers;

    PriceService(Store store, Receivables receivables, InventoryCatalog catalog, ExchangeRates rates, SaleOffers offers) {
        this.store = store;
        this.receivables = receivables;
        this.catalog = catalog;
        this.rates = rates;
        this.offers = offers;
    }

    @Transactional(readOnly = true)
    public List<PriceListDto> list() {
        var terms = terms();
        return lists().stream().map(l -> PriceListDto.of(l, customers(terms, l))).toList();
    }

    @Transactional(readOnly = true)
    public PriceListPricesDto get(String code) { return withPrices(byCode(code)); }

    public PriceListPricesDto create(CreatePriceListRequest r) {
        var list = PriceList.create(r.code(), r.name(), r.currencyCode());
        rates.toBase(list.getCurrencyCode(), BigDecimal.ONE, BusinessTime.today()); // a currency we know a rate of
        if (store.byCode(PriceList.class, list.getCode()) != null) {
            throw SalesErrors.priceListExists(list.getCode()).toException();
        }
        store.add(list);
        store.flushOr(SalesErrors.priceListExists(list.getCode()));
        setDefault(list, r.isDefault());
        return PriceListPricesDto.of(list, 0);
    }

    public PriceListPricesDto update(String code, UpdatePriceListRequest r) {
        return change(code, list -> {
            list.update(r.name(), r.isActive());
            setDefault(list, r.isDefault());
        });
    }

    /** Takes the place of the list that was the default: that one goes first, as the database allows one at a time. */
    private void setDefault(PriceList list, boolean isDefault) {
        if (isDefault && list.isActive()) {
            lists().stream().filter(l -> l != list && l.isDefault() && l.getCurrencyCode().equals(list.getCurrencyCode())).forEach(l -> l.setDefault(false));
            store.flush();
        }
        list.setDefault(isDefault);
        store.flush();
    }

    public PriceListPricesDto setPrices(String code, SetPricesRequest r) {
        if (r.prices() == null || r.prices().isEmpty() || r.prices().size() > PriceList.MAX_CHANGES) {
            throw SalesErrors.PRICES_REQUIRED.toException();
        }
        var items = r.prices().stream().map(p -> code(p.itemCode())).distinct().toList();
        var known = catalog.items(items).stream().map(ItemInfo::code).collect(Collectors.toSet());
        items.stream().filter(i -> !known.contains(i)).findFirst().ifPresent(i -> {
            throw SalesErrors.itemNotFound(i).toException();
        });
        return change(code, list -> r.prices().forEach(p -> list.setPrice(code(p.itemCode()), orZero(p.minQuantity()), p.effectiveFrom(), p.unitPrice())));
    }

    public PriceListPricesDto removePrice(String code, UUID priceId) {
        return change(code, list -> {
            if (!list.removePrice(priceId)) {
                throw SalesErrors.priceNotFound(priceId).toException();
            }
        });
    }

    private PriceListPricesDto change(String code, Consumer<PriceList> work) {
        var list = store.lock(PriceList.class, byCode(code).getId());
        work.accept(list);
        store.flush();
        return withPrices(list);
    }

    private PriceListPricesDto withPrices(PriceList list) { return PriceListPricesDto.of(list, customers(terms(), list)); }

    private static int customers(List<CustomerTerms> terms, PriceList list) { return (int) terms.stream().filter(t -> list.getId().equals(t.getPriceListId())).count(); }

    private List<PriceList> lists() { return store.list(PriceList.class, "select l from PriceList l order by l.code"); }

    private List<CustomerTerms> terms() { return store.list(CustomerTerms.class, "select t from CustomerTerms t order by t.customerCode"); }

    private PriceList byCode(String code) {
        var list = store.byCode(PriceList.class, code(code));
        if (list == null) {
            throw SalesErrors.priceListNotFound(code(code)).toException();
        }
        return list;
    }

    // ---- Customer terms

    @Transactional(readOnly = true)
    public List<CustomerTermsDto> listTerms() {
        var codes = lists().stream().collect(Collectors.toMap(PriceList::getId, PriceList::getCode));
        return terms().stream().map(t -> new CustomerTermsDto(t.getCustomerCode(), codes.get(t.getPriceListId()), t.getDiscountPercent())).toList();
    }

    /** Neither a list nor a discount: the customer has what everybody has. */
    public CustomerTermsDto setTerms(String customerCode, SetCustomerTermsRequest r) {
        var customer = receivables.customer(customerCode);
        if (customer == null) {
            throw SalesErrors.customerNotFound(customerCode).toException();
        }
        var list = clean(r.priceListCode()) == null ? null : byCode(r.priceListCode());
        if (list != null && (!list.isActive() || !list.getCurrencyCode().equals(customer.currencyCode()))) {
            throw SalesErrors.PRICE_LIST_IS_FIXED.toException();
        }
        var existing = termsOf(customer.code());
        var terms = existing != null ? existing : new CustomerTerms(customer.code());
        var discount = orZero(r.discountPercent());
        terms.set(list == null ? null : list.getId(), discount);
        var none = list == null && discount.signum() == 0;
        if (none && existing != null) {
            store.remove(terms);
        } else if (!none && existing == null) {
            store.add(terms);
        }
        store.flush();
        return new CustomerTermsDto(customer.code(), list == null ? null : list.getCode(), discount);
    }

    private CustomerTerms termsOf(String customerCode) { return store.first(CustomerTerms.class, "select t from CustomerTerms t where t.customerCode = ?1", customerCode); }

    // ---- What to propose

    /** For a customer, or (without one) for anybody in a currency. */
    @Transactional(readOnly = true)
    public SalePricesDto propose(String customerCode, String currencyCode, LocalDate date) {
        var customer = clean(customerCode) == null ? null : receivables.customer(customerCode);
        if (customer == null && clean(customerCode) != null) {
            throw SalesErrors.customerNotFound(customerCode).toException();
        }
        var currency = customer == null ? code(currencyCode) : customer.currencyCode();
        var prices = pricesFor(customer == null ? null : customer.code(), currency, date);
        return new SalePricesDto(prices.list() == null ? null : prices.list().getCode(), prices.list() == null ? null : prices.list().getName(), prices.discountPercent(),
            prices.prices().stream().sorted(Comparator.comparing(ListPrice::getItemCode).thenComparing(ListPrice::getMinQuantity))
                .map(p -> new SalePriceDto(p.getItemCode(), p.getMinQuantity(), p.getUnitPrice())).toList(),
            offers.on(currency, date).stream().map(o -> new SaleOfferDto(o.code(), o.name(), o.kind(), o.value(), o.quantity(), o.freeQuantity(), o.items())).toList());
    }

    /** customerCode null: anybody. */
    @Transactional(readOnly = true)
    public PricesFor pricesFor(String customerCode, String currencyCode, LocalDate date) {
        var terms = customerCode == null ? null : termsOf(customerCode);
        var fitting = lists().stream().filter(l -> l.isActive() && l.getCurrencyCode().equals(currencyCode)).toList(); // own list switched off, or the customer's currency changed: not used
        var own = terms == null ? null : fitting.stream().filter(l -> l.getId().equals(terms.getPriceListId())).findFirst().orElse(null);
        var standard = fitting.stream().filter(l -> l.isDefault() && l != own).findFirst().orElse(null);
        var prices = new ArrayList<ListPrice>(own == null ? List.of() : own.on(date));
        var has = prices.stream().map(ListPrice::getItemCode).collect(Collectors.toSet()); // an item is priced by one list, all its quantities
        if (standard != null) {
            standard.on(date).stream().filter(p -> !has.contains(p.getItemCode())).forEach(prices::add);
        }
        return new PricesFor(own != null ? own : standard, terms == null ? BigDecimal.ZERO : terms.getDiscountPercent(), prices);
    }
}
