package com.zen36.legal.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.legal.application.LegalDtos.*;
import com.zen36.legal.domain.*;
import java.math.BigDecimal;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Lawyers' invoices, which become supplier bills through {@link Payables} (reference = FEE number), so finance approves and pays them; and what the legal forms offer. */
@Service
@Transactional
public class LegalFeeService {

    private static final String EXPENSE = "Expense";

    private final Store store;
    private final DocumentNumbers numbers;
    private final Payables payables;
    private final ChartOfAccounts chart;
    private final TaxCalculator taxes;
    private final UserDirectory users;
    private final Live<LegalOptions> options;

    LegalFeeService(Store store, DocumentNumbers numbers, Payables payables, ChartOfAccounts chart, TaxCalculator taxes, UserDirectory users, Live<LegalOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.payables = payables;
        this.chart = chart;
        this.taxes = taxes;
        this.users = users;
        this.options = options;
    }

    /** Fees of cases only for who may see cases, fees of contracts for who may see contracts. */
    @Transactional(readOnly = true)
    public List<LegalFeeDto> list(UUID caseId, UUID contractId) {
        return store.list(LegalFee.class, "select f from LegalFee f where (?1 is null or f.caseId = ?1) and (?2 is null or f.contractId = ?2) order by f.number desc", caseId, contractId).stream()
            .filter(f -> f.getCaseId() == null ? LegalService.seesContracts() : LegalService.seesCases()).map(LegalFeeDto::of).toList();
    }

    /** The fee and its bill are saved together. */
    public LegalFeeDto create(CreateLegalFeeRequest r) {
        if (r.caseId() != null && store.find(LegalCase.class, r.caseId()) == null) {
            throw LegalErrors.caseNotFound(r.caseId()).toException();
        }
        if (r.contractId() != null && store.find(LegalContract.class, r.contractId()) == null) {
            throw LegalErrors.contractNotFound(r.contractId()).toException();
        }
        var supplier = payables.supplier(code(r.supplierCode()));
        if (supplier == null || !supplier.isActive()) {
            throw LegalErrors.supplierNotFound(code(r.supplierCode())).toException();
        }
        var number = numbers.next(LegalService.SCHEMA, "FEE", "FEE");
        var fee = new LegalFee(number, new LegalFee.Invoice(r.caseId(), r.contractId(), supplier.code(), r.supplierInvoiceNumber(), r.invoiceDate(), r.description(), r.amount(), account(r), r.taxCode()));
        if (payables.findBill(fee.getSupplierCode(), fee.getSupplierInvoiceNumber()) != null) {
            throw LegalErrors.feeDuplicate(fee.getSupplierCode(), fee.getSupplierInvoiceNumber()).toException();
        }
        var bill = payables.createBill(new Payables.CreateBillCommand(fee.getSupplierCode(), fee.getSupplierInvoiceNumber(), fee.getInvoiceDate(), number, "Legal fee " + number,
            List.of(new Payables.Line(fee.getDescription(), fee.getExpenseAccountCode(), BigDecimal.ONE, fee.getAmount(), fee.getTaxCode())), "legal"));
        fee.linkBill(bill.billId(), bill.number(), bill.grossTotal());
        store.add(fee);
        store.flush();
        return LegalFeeDto.of(fee);
    }

    private String account(CreateLegalFeeRequest r) {
        var account = clean(r.expenseAccountCode()) == null ? options.get().feesExpenseAccountCode() : clean(r.expenseAccountCode());
        if (account == null) {
            throw LegalErrors.FEES_ACCOUNT_NOT_SET.toException();
        }
        if (chart.activeAccounts().stream().noneMatch(a -> a.code().equals(account) && a.type().equals(EXPENSE))) {
            throw LegalErrors.accountInvalid(account).toException();
        }
        return account;
    }

    /** For users who may see neither the ledger nor the user list. */
    @Transactional(readOnly = true)
    public LegalChoicesDto choices() {
        return new LegalChoicesDto(users.activeUsers().stream().map(u -> new LegalChoiceDto(u.userName(), u.displayName())).toList(),
            payables.suppliers().stream().filter(Payables.PartyName::isActive).map(s -> new LegalChoiceDto(s.code(), s.name())).toList(),
            chart.activeAccounts().stream().filter(a -> a.type().equals(EXPENSE)).map(a -> new LegalChoiceDto(a.code(), a.name())).toList(),
            taxes.usable().stream().map(t -> new LegalChoiceDto(t.code(), t.name())).toList(), options.get().feesExpenseAccountCode(), options.get().currencyCode());
    }
}
