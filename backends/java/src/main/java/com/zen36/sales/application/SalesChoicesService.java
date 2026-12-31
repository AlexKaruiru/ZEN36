package com.zen36.sales.application;

import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxCalculator.TaxCodeInfo;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.sales.application.SalesDtos.*;
import java.util.HashMap;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What the sales forms offer, for users who may see neither the ledger nor the inventory. */
@Service
@Transactional(readOnly = true)
public class SalesChoicesService {

    private final Receivables receivables;
    private final InventoryCatalog inventory;
    private final ChartOfAccounts accounts;
    private final TaxCalculator taxes;
    private final ExchangeRates rates;

    SalesChoicesService(Receivables receivables, InventoryCatalog inventory, ChartOfAccounts accounts, TaxCalculator taxes, ExchangeRates rates) {
        this.receivables = receivables;
        this.inventory = inventory;
        this.accounts = accounts;
        this.taxes = taxes;
        this.rates = rates;
    }

    public SalesChoicesDto get() {
        var taxOf = new HashMap<String, String>();
        inventory.selling(null).forEach(s -> taxOf.put(s.itemCode(), s.taxCode()));
        return new SalesChoicesDto(rates.baseCurrency(),
            receivables.customers().stream().map(c -> new SalesCustomerChoiceDto(c.code(), c.name(), c.currencyCode(), c.isActive())).toList(),
            inventory.allItems().stream().map(i -> new SalesItemChoiceDto(i.code(), i.name(), i.isActive(), taxOf.get(i.code()))).toList(),
            inventory.allWarehouses().stream().map(w -> new SalesChoiceDto(w.code(), w.name(), w.isActive())).toList(),
            accounts.activeAccounts().stream().filter(a -> SalesAccounts.INCOME.contains(a.type())).map(a -> new SalesChoiceDto(a.code(), a.name(), true)).toList(),
            taxes.usable().stream().filter(TaxCodeInfo::forSales).map(t -> new SalesTaxChoiceDto(t.code(), t.name(), t.rate())).toList());
    }
}
