package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.application.DocumentSupport.Input;
import com.zen36.ledger.application.LedgerDtos.ApprovalDecisionRequest;
import com.zen36.ledger.application.PayablesDtos.*;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.domain.AccountType;
import com.zen36.ledger.domain.ApBill;
import com.zen36.ledger.domain.ApPayment;
import com.zen36.ledger.domain.Supplier;
import com.zen36.ledger.domain.LedgerErrors;
import com.zen36.ledger.domain.Rules;
import com.zen36.ledger.domain.Settlement;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Suppliers, bills, payments and aged payables: SupplierService, ApBillService and ApPaymentService in .NET. */
@Service
@Transactional
public class PayablesService implements Payables {

    private final Store store;
    private final DocumentSupport documents;
    private final ExchangeRates exchange;
    private final PostingService posting;
    private final ApprovalPolicy approvals;

    public PayablesService(Store store, DocumentSupport documents, ExchangeRates exchange, PostingService posting, ApprovalPolicy approvals) {
        this.store = store;
        this.documents = documents;
        this.exchange = exchange;
        this.posting = posting;
        this.approvals = approvals;
    }

    // ---- Suppliers

    public List<SupplierDto> listSuppliers() {
        return store.list(Supplier.class, "select c from Supplier c order by c.code").stream().map(SupplierDto::of).toList();
    }

    public SupplierDto getSupplier(String code) { return SupplierDto.of(findSupplier(code)); }

    public SupplierDto createSupplier(CreateSupplierRequest r) {
        var supplier = Supplier.create(r.code(), r.name(), r.currencyCode(), r.payableAccountCode(), r.paymentTermsDays() == null ? 0 : r.paymentTermsDays(),
            r.taxNumber(), r.email());
        if (store.byCode(Supplier.class, supplier.getCode()) != null) {
            throw LedgerErrors.supplierCodeTaken(supplier.getCode()).toException();
        }
        SetupServices.activeCurrency(store, supplier.getCurrencyCode());
        SetupServices.activeAccount(store, supplier.getPayableAccountCode(), AccountType.Liability);
        store.add(supplier);
        store.flushOr(LedgerErrors.supplierCodeTaken(supplier.getCode()));
        return SupplierDto.of(supplier);
    }

    public SupplierDto updateSupplier(String code, UpdateSupplierRequest r) {
        return changeSupplier(code, c -> c.update(r.name(), r.paymentTermsDays() == null ? 0 : r.paymentTermsDays(), r.taxNumber(), r.email()));
    }

    public SupplierDto activateSupplier(String code) { return changeSupplier(code, Supplier::activate); }

    public SupplierDto deactivateSupplier(String code) { return changeSupplier(code, Supplier::deactivate); }

    // ---- Bills

    public List<BillDto> listBills(String supplierCode, boolean openOnly) {
        return bills(supplierCode, openOnly).stream().map(BillDto::of).toList();
    }

    public BillDto getBill(UUID id) {
        var bill = store.find(ApBill.class, id);
        if (bill == null) {
            throw LedgerErrors.billNotFound(id).toException();
        }
        return BillDto.of(bill);
    }

    public BillDto createBill(CreateBillRequest r) { return save(null, r); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public BillDto correctBill(UUID id, CreateBillRequest r) { return save(id, r); }

    private BillDto save(UUID correctId, CreateBillRequest r) {
        return BillDto.of(save(correctId, null, r.supplierCode(), r.supplierInvoiceNumber(), r.billDate(), r.reference(), r.description(),
            r.lines().stream().map(l -> new Input(l.description(), l.expenseAccountCode(), l.quantity(), l.unitPrice(), l.taxCode())).toList()));
    }

    public BillDto approveBill(UUID id, ApprovalDecisionRequest decision) {
        var bill = lockBill(id);
        bill.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(bill);
        return BillDto.of(bill);
    }

    public BillDto rejectBill(UUID id, ApprovalDecisionRequest decision) {
        var bill = lockBill(id);
        bill.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return BillDto.of(bill);
    }

    /** Unpaid posted bills by days past due on asOf (default today), in each supplier's currency. */
    public List<ApAgingRowDto> aging(LocalDate asOf) {
        var day = asOf == null ? BusinessTime.today() : asOf;
        var names = store.list(Supplier.class, "select c from Supplier c").stream().collect(Collectors.toMap(Supplier::getCode, Supplier::getName));
        return bills(null, true).stream().filter(i -> !i.getBillDate().isAfter(day))
            .collect(Collectors.groupingBy(i -> List.of(i.getSupplierCode(), i.getCurrencyCode()))).entrySet().stream().map(g -> {
                var a = DocumentSupport.aging(g.getValue(), day, ApBill::getDueDate, ApBill::outstanding);
                var code = g.getKey().getFirst();
                return new ApAgingRowDto(code, names.getOrDefault(code, code), g.getKey().getLast(), a.current(), a.days1To30(), a.days31To60(), a.days61To90(), a.over90(), a.total());
            }).sorted(java.util.Comparator.comparing(ApAgingRowDto::supplierCode)).toList();
    }

    private ApBill save(UUID correctId, String sourceModule, String supplierCode, String supplierInvoiceNumber, LocalDate billDate, String reference, String description, List<Input> input) {
        var supplier = findSupplier(supplierCode);
        var currency = SetupServices.currency(store, supplier.getCurrencyCode());
        var theirNumber = supplierInvoiceNumber == null ? "" : supplierInvoiceNumber.trim();
        var duplicate = LedgerErrors.billDuplicate(supplier.getCode(), theirNumber);
        var same = bySupplierInvoice(supplier.getCode(), theirNumber);
        if (same != null && !same.getId().equals(correctId)) {
            throw duplicate.toException();
        }
        var lines = documents.price(input, currency, LedgerErrors::billLineInvalid);
        var existing = correctId == null ? null : lockBill(correctId);
        var created = ApBill.create(existing == null ? documents.nextNumber("ap_bill", "BILL") : existing.getNumber(), supplier, theirNumber, billDate, reference, description, lines.stream().map(l ->
            new ApBill.LineSpec(l.input().description(), l.input().accountCode(), l.input().quantity(), l.input().unitPrice(), l.taxCode(), l.net(), l.tax(),
                currency.isBase() ? null : l.input().baseNet())).toList());
        var bill = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flushOr(duplicate); // before it can be approved by policy: content changes only while it waits
        } else {
            created.setSource(sourceModule);
        }
        approvals.apply(bill, ApBill.RECORD_TYPE);
        if (existing == null) {
            store.add(bill);
        }
        store.flushOr(duplicate);
        if (bill.isApproved()) {
            post(bill);
        }
        store.flush();
        return bill;
    }

    /** Dr each expense account, Dr each tax code's input account, Cr payable, in base currency at the bill date's rate. */
    private void post(ApBill bill) {
        var supplier = findSupplier(bill.getSupplierCode());
        var base = SetupServices.base(store);
        var conversion = exchange.toBase(bill.getCurrencyCode(), bill.getGrossTotal(), bill.getBillDate());
        var debits = DocumentSupport.totals();
        for (var line : bill.getLines()) {
            documents.add(debits, line.getExpenseAccountCode(), line.getNet(), line.getBaseNet(), conversion.rate(), base);
            if (line.getTax().signum() != 0) {
                DocumentSupport.add(debits, documents.tax(line.getTaxCode()).getInputAccountCode(), line.getTax(), conversion.rate(), base);
            }
        }
        var lines = new ArrayList<PostingLine>();
        lines.add(new PostingLine(supplier.getPayableAccountCode(), BigDecimal.ZERO, Rules.sum(debits.values(), v -> v),
            bill.getSupplierCode() + " " + bill.getNumber() + " (" + bill.getSupplierInvoiceNumber() + ")"));
        debits.forEach((account, amount) -> {
            if (amount.signum() != 0) {
                lines.add(new PostingLine(account, amount.max(BigDecimal.ZERO), amount.negate().max(BigDecimal.ZERO), null)); // a credit is an exchange gain
            }
        });
        var journal = posting.post(new PostJournalCommand(bill.getBillDate(), bill.getNumber(),
            "AP bill " + bill.getNumber() + " " + bill.getSupplierCode(), lines, "fin", null));
        bill.markPosted(journal.journalId(), conversion.rate(), conversion.rateDate());
        store.flush();
    }

    // ---- Payments

    public List<PaymentDto> listPayments(String supplierCode) {
        return store.top(ApPayment.class, Store.LIST_LIMIT, "select r from ApPayment r where ?1 = '' or r.supplierCode = ?1 order by r.paymentDate desc, r.number desc",
            Rules.code(supplierCode)).stream().map(PaymentDto::of).toList();
    }

    public PaymentDto getPayment(UUID id) {
        var payment = store.find(ApPayment.class, id);
        if (payment == null) {
            throw LedgerErrors.paymentNotFound(id).toException();
        }
        return PaymentDto.of(payment);
    }

    public PaymentDto createPayment(CreatePaymentRequest r) { return save(null, r); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public PaymentDto correctPayment(UUID id, CreatePaymentRequest r) { return save(id, r); }

    private PaymentDto save(UUID correctId, CreatePaymentRequest r) {
        var supplier = findSupplier(r.supplierCode());
        var currency = SetupServices.currency(store, supplier.getCurrencyCode());
        var bank = documents.moneyAccount(r.bankAccountCode());
        var allocations = (r.allocations() == null ? List.<PaymentAllocationRequest>of() : r.allocations()).stream()
            .map(a -> new Settlement.Allocation(a.billId(), a.amount())).toList();
        var existing = correctId == null ? null : lockPayment(correctId);
        var created = ApPayment.create(existing == null ? documents.nextNumber("ap_payment", "PAY") : existing.getNumber(), supplier, r.paymentDate(), r.amount(), currency.getDecimalPlaces(), bank.getCode(),
            r.reference(), allocations);
        // Early check for a clear error; checked again under row locks when the payment posts.
        allocations.forEach(a -> allocatable(store.find(ApBill.class, a.documentId()), a, supplier));
        var payment = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush();
        }
        approvals.apply(payment, ApPayment.RECORD_TYPE);
        if (existing == null) {
            store.add(payment);
        }
        if (payment.isApproved()) {
            post(payment);
        }
        store.flush();
        return PaymentDto.of(payment);
    }

    public PaymentDto approvePayment(UUID id, ApprovalDecisionRequest decision) {
        var payment = lockPayment(id);
        payment.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(payment);
        return PaymentDto.of(payment);
    }

    public PaymentDto rejectPayment(UUID id, ApprovalDecisionRequest decision) {
        var payment = lockPayment(id);
        payment.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return PaymentDto.of(payment);
    }

    /** Settles the allocated bills under row locks and posts Dr payable, Cr bank, +/- realised FX. */
    private void post(ApPayment payment) {
        store.flush(); // lockAll reads rows again
        var supplier = findSupplier(payment.getSupplierCode());
        var base = SetupServices.base(store);
        var locked = store.lockAll(ApBill.class, payment.getAllocations().stream().map(a -> a.getApBillId()).toList()).stream()
            .collect(Collectors.toMap(ApBill::getId, Function.identity()));
        var settled = new ArrayList<Settlement.AllocatedDocument>();
        for (var a : payment.getAllocations()) {
            var bill = allocatable(locked.get(a.getApBillId()), new Settlement.Allocation(a.getApBillId(), a.getAmount()), supplier);
            bill.applyPayment(a.getAmount());
            settled.add(new Settlement.AllocatedDocument(a.getAmount(), bill.getExchangeRate()));
        }
        var conversion = exchange.toBase(payment.getCurrencyCode(), payment.getAmount(), payment.getPaymentDate());
        var split = Settlement.split(payment.getAmount(), conversion.rate(), settled, base);
        var memo = payment.getSupplierCode() + " " + payment.getNumber();
        var lines = new ArrayList<PostingLine>();
        lines.add(new PostingLine(supplier.getPayableAccountCode(), split.control(), BigDecimal.ZERO, memo));
        lines.add(new PostingLine(payment.getBankAccountCode(), BigDecimal.ZERO, split.cash(), memo));
        if (split.difference().signum() != 0) {
            lines.add(documents.realisedFx(split.difference().negate()));
        }
        var journal = posting.post(new PostJournalCommand(payment.getPaymentDate(), payment.getNumber(),
            "AP payment " + payment.getNumber() + " " + payment.getSupplierCode(), lines, "fin", null));
        payment.markPosted(journal.journalId(), conversion.rate(), conversion.rateDate());
        store.flush();
    }

    private static ApBill allocatable(ApBill bill, Settlement.Allocation a, Supplier supplier) {
        if (bill == null) {
            throw LedgerErrors.billNotFound(a.documentId()).toException();
        }
        if (!bill.getSupplierId().equals(supplier.getId())) {
            throw LedgerErrors.allocationWrongSupplier(a.documentId()).toException();
        }
        bill.checkPayment(a.amount());
        return bill;
    }

    // ---- For other modules

    @Override
    public BillCreated createBill(CreateBillCommand c) {
        var bill = save(null, c.sourceModule(), c.supplierCode(), c.supplierInvoiceNumber(), c.billDate(), c.reference(), c.description(),
            c.lines().stream().map(l -> new Input(l.description(), l.expenseAccountCode(), l.quantity(), l.unitPrice(), l.taxCode(), l.baseNet())).toList());
        return new BillCreated(bill.getId(), bill.getNumber(), bill.getGrossTotal(), bill.isPosted());
    }

    @Override
    public SupplierInfo supplier(String supplierCode) {
        var c = store.byCode(Supplier.class, Rules.code(supplierCode));
        return c == null ? null : new SupplierInfo(c.getCode(), c.getName(), c.getCurrencyCode(), SetupServices.currency(store, c.getCurrencyCode()).isBase(), c.isActive());
    }

    @Override
    public List<PartyName> suppliers() {
        return store.list(Supplier.class, "select c from Supplier c order by c.code").stream().map(c -> new PartyName(c.getCode(), c.getName(), c.getCurrencyCode(), c.isActive())).toList();
    }

    @Override
    public ExistingBill findBill(String supplierCode, String supplierInvoiceNumber) {
        var bill = supplierInvoiceNumber == null ? null : bySupplierInvoice(Rules.code(supplierCode), supplierInvoiceNumber.trim());
        return bill == null ? null : new ExistingBill(bill.getId(), bill.getNumber(), bill.getReference(), bill.getGrossTotal(), bill.isPosted());
    }

    private ApBill bySupplierInvoice(String supplierCode, String number) {
        return store.first(ApBill.class, "select b from ApBill b where b.supplierCode = ?1 and b.supplierInvoiceNumber = ?2", supplierCode, number);
    }

    private List<ApBill> bills(String supplierCode, boolean openOnly) {
        return store.top(ApBill.class, Store.LIST_LIMIT, "select i from ApBill i where (?1 = '' or i.supplierCode = ?1)"
            + (openOnly ? " and i.journalId is not null and i.amountPaid < i.grossTotal" : "") + " order by i.billDate desc, i.number desc", Rules.code(supplierCode));
    }

    private Supplier findSupplier(String code) {
        var supplier = store.byCode(Supplier.class, Rules.code(code));
        if (supplier == null) {
            throw LedgerErrors.supplierNotFound(code).toException();
        }
        return supplier;
    }

    private SupplierDto changeSupplier(String code, Consumer<Supplier> change) {
        var supplier = findSupplier(code);
        change.accept(supplier);
        store.flush();
        return SupplierDto.of(supplier);
    }

    private ApBill lockBill(UUID id) {
        var bill = store.lock(ApBill.class, id);
        if (bill == null) {
            throw LedgerErrors.billNotFound(id).toException();
        }
        return bill;
    }

    private ApPayment lockPayment(UUID id) {
        var payment = store.lock(ApPayment.class, id);
        if (payment == null) {
            throw LedgerErrors.paymentNotFound(id).toException();
        }
        return payment;
    }
}
