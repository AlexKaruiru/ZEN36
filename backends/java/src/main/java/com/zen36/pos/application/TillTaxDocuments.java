package com.zen36.pos.application;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.TaxDocumentSource;
import com.zen36.ledger.contracts.TaxRegister.Kind;
import com.zen36.ledger.contracts.TaxRegister.TaxDocument;
import com.zen36.ledger.contracts.TaxRegister.TaxLine;
import com.zen36.pos.domain.PosSale;
import com.zen36.pos.domain.SaleStatus;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Every receipt of a posted shift for the VAT return and eTIMS, on the day it was sold (a shift can end after midnight). */
@Service
@Transactional(readOnly = true)
class TillTaxDocuments implements TaxDocumentSource {

    private final Store store;

    private final ExchangeRates rates;

    TillTaxDocuments(Store store, ExchangeRates rates) {
        this.store = store;
        this.rates = rates;
    }

    @Override
    public List<TaxDocument> taxDocuments(LocalDate from, LocalDate to) {
        var currency = rates.baseCurrency();
        return store.list(PosSale.class, "select s from PosSale s where s.status = ?1 and s.soldAt >= ?2 and s.soldAt < ?3"
                + " and exists (select h.id from Shift h where h.id = s.shiftId and h.journalNumber is not null)", SaleStatus.Completed, BusinessTime.startOf(from),
                BusinessTime.startOf(to.plusDays(1))).stream()
            .map(s -> new TaxDocument(Kind.Sale, s.getNumber(), null, BusinessTime.dayOf(s.getSoldAt()), "", s.getCustomerName() == null ? "Till customer" : s.getCustomerName(),
                null, currency, "Till receipt",
                s.getLines().stream().map(l -> new TaxLine(l.getDescription(), l.getTaxCode(), BigDecimal.ZERO, l.getNet(), l.getTax())).toList(), false))
            .toList();
    }
}
