package com.zen36.procurement.application;

import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.TaxCalculator.TaxCodeInfo;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.procurement.application.ProcurementDtos.*;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What the purchase forms offer, for users who may see neither the ledger nor the inventory. */
@Service
@Transactional(readOnly = true)
public class PurchaseChoicesService {

    private final Payables payables;
    private final InventoryCatalog inventory;
    private final ChartOfAccounts accounts;
    private final TaxCalculator taxes;

    PurchaseChoicesService(Payables payables, InventoryCatalog inventory, ChartOfAccounts accounts, TaxCalculator taxes) {
        this.payables = payables;
        this.inventory = inventory;
        this.accounts = accounts;
        this.taxes = taxes;
    }

    public PurchaseChoicesDto get() {
        return new PurchaseChoicesDto(
            payables.suppliers().stream().map(s -> new PurchaseSupplierChoiceDto(s.code(), s.name(), s.currencyCode(), s.isActive())).toList(),
            inventory.allItems().stream().map(i -> new PurchaseItemChoiceDto(i.code(), i.name(), i.isActive(), i.tracksBatches())).toList(),
            inventory.allWarehouses().stream().map(w -> new PurchaseChoiceDto(w.code(), w.name(), w.isActive())).toList(),
            accounts.activeAccounts().stream().filter(a -> ProcAccounts.EXPENSE_OR_ASSET.contains(a.type())).map(a -> new PurchaseChoiceDto(a.code(), a.name(), true)).toList(),
            taxes.usable().stream().filter(TaxCodeInfo::forPurchases).map(t -> new PurchaseTaxChoiceDto(t.code(), t.name(), t.rate())).toList());
    }
}
