package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.application.DocumentSupport.Input;
import com.zen36.ledger.application.LedgerDtos.ApprovalDecisionRequest;
import com.zen36.ledger.application.ReceivablesDtos.*;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.domain.AccountType;
import com.zen36.ledger.domain.ArInvoice;
import com.zen36.ledger.domain.ArReceipt;
import com.zen36.ledger.domain.Customer;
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

/** Customers, invoices, receipts and aged receivables: CustomerService, ArInvoiceService and ArReceiptService in .NET. */
@Service
@Transactional
public class ReceivablesService implements Receivables {

    private final Store store;
    private final DocumentSupport documents;
    private final ExchangeRates exchange;
    private final PostingService posting;
    private final ApprovalPolicy approvals;

    public ReceivablesService(Store store, DocumentSupport documents, ExchangeRates exchange, PostingService posting, ApprovalPolicy approvals) {
        this.store = store;
        this.documents = documents;
        this.exchange = exchange;
        this.posting = posting;
        this.approvals = approvals;
    }

    // ---- Customers

    public List<CustomerDto> listCustomers() {
        return store.list(Customer.class, "select c from Customer c order by c.code").stream().map(CustomerDto::of).toList();
    }

    public CustomerDto getCustomer(String code) { return CustomerDto.of(findCustomer(code)); }

    public CustomerDto createCustomer(CreateCustomerRequest r) {
        var customer = Customer.create(r.code(), r.name(), r.currencyCode(), r.receivableAccountCode(), r.paymentTermsDays() == null ? 0 : r.paymentTermsDays(),
            r.creditLimit(), r.taxNumber(), r.email());
        if (store.byCode(Customer.class, customer.getCode()) != null) {
            throw LedgerErrors.customerCodeTaken(customer.getCode()).toException();
        }
        SetupServices.activeCurrency(store, customer.getCurrencyCode());
        SetupServices.activeAccount(store, customer.getReceivableAccountCode(), AccountType.Asset);
        store.add(customer);
        store.flushOr(LedgerErrors.customerCodeTaken(customer.getCode()));
        return CustomerDto.of(customer);
    }

    public CustomerDto updateCustomer(String code, UpdateCustomerRequest r) {
        return changeCustomer(code, c -> c.update(r.name(), r.paymentTermsDays() == null ? 0 : r.paymentTermsDays(), r.creditLimit(), r.taxNumber(), r.email()));
    }

    public CustomerDto activateCustomer(String code) { return changeCustomer(code, Customer::activate); }

    public CustomerDto deactivateCustomer(String code) { return changeCustomer(code, Customer::deactivate); }

    // ---- Invoices

    public List<InvoiceDto> listInvoices(String customerCode, boolean openOnly) {
        return invoices(customerCode, openOnly).stream().map(InvoiceDto::of).toList();
    }

    public InvoiceDto getInvoice(UUID id) {
        var invoice = store.find(ArInvoice.class, id);
        if (invoice == null) {
            throw LedgerErrors.invoiceNotFound(id).toException();
        }
        return InvoiceDto.of(invoice);
    }

    public InvoiceDto createInvoice(CreateInvoiceRequest r) { return save(null, r); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public InvoiceDto correctInvoice(UUID id, CreateInvoiceRequest r) { return save(id, r); }

    private InvoiceDto save(UUID correctId, CreateInvoiceRequest r) {
        return InvoiceDto.of(save(correctId, null, false, r.customerCode(), r.invoiceDate(), r.reference(), r.description(),
            r.lines().stream().map(l -> new Input(l.description(), l.incomeAccountCode(), l.quantity(), l.unitPrice(), l.taxCode())).toList()));
    }

    public InvoiceDto approveInvoice(UUID id, ApprovalDecisionRequest decision) {
        var invoice = lockInvoice(id);
        invoice.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(invoice);
        return InvoiceDto.of(invoice);
    }

    public InvoiceDto rejectInvoice(UUID id, ApprovalDecisionRequest decision) {
        var invoice = lockInvoice(id);
        invoice.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return InvoiceDto.of(invoice);
    }

    /** Unpaid posted invoices by days past due on asOf (default today), in each customer's currency. */
    public List<AgingRowDto> aging(LocalDate asOf) {
        var day = asOf == null ? BusinessTime.today() : asOf;
        var names = store.list(Customer.class, "select c from Customer c").stream().collect(Collectors.toMap(Customer::getCode, Customer::getName));
        return invoices(null, true).stream().filter(i -> !i.getInvoiceDate().isAfter(day))
            .collect(Collectors.groupingBy(i -> List.of(i.getCustomerCode(), i.getCurrencyCode()))).entrySet().stream().map(g -> {
                var a = DocumentSupport.aging(g.getValue(), day, ArInvoice::getDueDate, ArInvoice::outstanding);
                var code = g.getKey().getFirst();
                return new AgingRowDto(code, names.getOrDefault(code, code), g.getKey().getLast(), a.current(), a.days1To30(), a.days31To60(), a.days61To90(), a.over90(), a.total());
            }).sorted(java.util.Comparator.comparing(AgingRowDto::customerCode)).toList();
    }

    private ArInvoice save(UUID correctId, String sourceModule, boolean creditChecked, String customerCode, LocalDate invoiceDate, String reference, String description, List<Input> input) {
        var customer = findCustomer(customerCode);
        var currency = SetupServices.currency(store, customer.getCurrencyCode());
        var lines = documents.price(input, currency, LedgerErrors::invoiceLineInvalid);
        if (customer.getCreditLimit() != null && !creditChecked) {
            var open = unpaid(customer).stream().filter(i -> !i.getId().equals(correctId)).toList();
            var wouldOwe = Rules.sum(open, ArInvoice::outstanding).add(Rules.sum(lines, l -> l.net().add(l.tax())));
            if (wouldOwe.compareTo(customer.getCreditLimit()) > 0) {
                throw LedgerErrors.creditLimitExceeded(customer.getCode(), customer.getCreditLimit(), wouldOwe).toException();
            }
        }
        var existing = correctId == null ? null : lockInvoice(correctId);
        var created = ArInvoice.create(existing == null ? documents.nextNumber("ar_invoice", "INV") : existing.getNumber(), customer, invoiceDate, reference, description, lines.stream().map(l ->
            new ArInvoice.LineSpec(l.input().description(), l.input().accountCode(), l.input().quantity(), l.input().unitPrice(), l.taxCode(), l.net(), l.tax())).toList());
        var invoice = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush(); // before it can be approved by policy: content changes only while it waits
        } else {
            created.setSource(sourceModule);
        }
        approvals.apply(invoice, ArInvoice.RECORD_TYPE);
        if (existing == null) {
            store.add(invoice);
        }
        if (invoice.isApproved()) {
            post(invoice);
        }
        store.flush();
        return invoice;
    }

    /** Dr receivable, Cr each income account, Cr each tax code's output account, in base currency at the invoice date's rate. */
    private void post(ArInvoice invoice) {
        var customer = findCustomer(invoice.getCustomerCode());
        var base = SetupServices.base(store);
        var conversion = exchange.toBase(invoice.getCurrencyCode(), invoice.getGrossTotal(), invoice.getInvoiceDate());
        var credits = DocumentSupport.totals();
        for (var line : invoice.getLines()) {
            DocumentSupport.add(credits, line.getIncomeAccountCode(), line.getNet(), conversion.rate(), base);
            if (line.getTax().signum() != 0) {
                DocumentSupport.add(credits, documents.tax(line.getTaxCode()).getOutputAccountCode(), line.getTax(), conversion.rate(), base);
            }
        }
        var lines = new ArrayList<PostingLine>();
        lines.add(new PostingLine(customer.getReceivableAccountCode(), Rules.sum(credits.values(), v -> v), BigDecimal.ZERO, invoice.getCustomerCode() + " " + invoice.getNumber()));
        credits.forEach((account, amount) -> {
            if (amount.signum() != 0) {
                lines.add(new PostingLine(account, BigDecimal.ZERO, amount, null));
            }
        });
        var journal = posting.post(new PostJournalCommand(invoice.getInvoiceDate(), invoice.getNumber(),
            "AR invoice " + invoice.getNumber() + " " + invoice.getCustomerCode(), lines, "fin", null));
        invoice.markPosted(journal.journalId(), conversion.rate(), conversion.rateDate());
        store.flush();
    }

    // ---- Receipts

    public List<ReceiptDto> listReceipts(String customerCode) {
        return store.top(ArReceipt.class, Store.LIST_LIMIT, "select r from ArReceipt r where ?1 = '' or r.customerCode = ?1 order by r.receiptDate desc, r.number desc",
            Rules.code(customerCode)).stream().map(ReceiptDto::of).toList();
    }

    public ReceiptDto getReceipt(UUID id) {
        var receipt = store.find(ArReceipt.class, id);
        if (receipt == null) {
            throw LedgerErrors.receiptNotFound(id).toException();
        }
        return ReceiptDto.of(receipt);
    }

    public ReceiptDto createReceipt(CreateReceiptRequest r) { return save(null, r); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public ReceiptDto correctReceipt(UUID id, CreateReceiptRequest r) { return save(id, r); }

    private ReceiptDto save(UUID correctId, CreateReceiptRequest r) {
        var customer = findCustomer(r.customerCode());
        var currency = SetupServices.currency(store, customer.getCurrencyCode());
        var bank = documents.moneyAccount(r.bankAccountCode());
        var allocations = (r.allocations() == null ? List.<AllocationRequest>of() : r.allocations()).stream()
            .map(a -> new Settlement.Allocation(a.invoiceId(), a.amount())).toList();
        var existing = correctId == null ? null : lockReceipt(correctId);
        var created = ArReceipt.create(existing == null ? documents.nextNumber("ar_receipt", "RCT") : existing.getNumber(), customer, r.receiptDate(), r.amount(), currency.getDecimalPlaces(), bank.getCode(),
            r.reference(), allocations);
        // Early check for a clear error; checked again under row locks when the receipt posts.
        allocations.forEach(a -> allocatable(store.find(ArInvoice.class, a.documentId()), a, customer));
        var receipt = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush();
        }
        approvals.apply(receipt, ArReceipt.RECORD_TYPE);
        if (existing == null) {
            store.add(receipt);
        }
        if (receipt.isApproved()) {
            post(receipt);
        }
        store.flush();
        return ReceiptDto.of(receipt);
    }

    public ReceiptDto approveReceipt(UUID id, ApprovalDecisionRequest decision) {
        var receipt = lockReceipt(id);
        receipt.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(receipt);
        return ReceiptDto.of(receipt);
    }

    public ReceiptDto rejectReceipt(UUID id, ApprovalDecisionRequest decision) {
        var receipt = lockReceipt(id);
        receipt.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return ReceiptDto.of(receipt);
    }

    /** Settles the allocated invoices under row locks and posts Dr bank, Cr receivable, +/- realised FX. */
    private void post(ArReceipt receipt) {
        store.flush(); // lockAll reads rows again
        var customer = findCustomer(receipt.getCustomerCode());
        var base = SetupServices.base(store);
        var locked = store.lockAll(ArInvoice.class, receipt.getAllocations().stream().map(a -> a.getArInvoiceId()).toList()).stream()
            .collect(Collectors.toMap(ArInvoice::getId, Function.identity()));
        var settled = new ArrayList<Settlement.AllocatedDocument>();
        for (var a : receipt.getAllocations()) {
            var invoice = allocatable(locked.get(a.getArInvoiceId()), new Settlement.Allocation(a.getArInvoiceId(), a.getAmount()), customer);
            invoice.applyPayment(a.getAmount());
            settled.add(new Settlement.AllocatedDocument(a.getAmount(), invoice.getExchangeRate()));
        }
        var conversion = exchange.toBase(receipt.getCurrencyCode(), receipt.getAmount(), receipt.getReceiptDate());
        var split = Settlement.split(receipt.getAmount(), conversion.rate(), settled, base);
        var memo = receipt.getCustomerCode() + " " + receipt.getNumber();
        var lines = new ArrayList<PostingLine>();
        lines.add(new PostingLine(receipt.getBankAccountCode(), split.cash(), BigDecimal.ZERO, memo));
        lines.add(new PostingLine(customer.getReceivableAccountCode(), BigDecimal.ZERO, split.control(), memo));
        if (split.difference().signum() != 0) {
            lines.add(documents.realisedFx(split.difference()));
        }
        var journal = posting.post(new PostJournalCommand(receipt.getReceiptDate(), receipt.getNumber(),
            "AR receipt " + receipt.getNumber() + " " + receipt.getCustomerCode(), lines, "fin", null));
        receipt.markPosted(journal.journalId(), conversion.rate(), conversion.rateDate());
        store.flush();
    }

    private static ArInvoice allocatable(ArInvoice invoice, Settlement.Allocation a, Customer customer) {
        if (invoice == null) {
            throw LedgerErrors.invoiceNotFound(a.documentId()).toException();
        }
        if (!invoice.getCustomerId().equals(customer.getId())) {
            throw LedgerErrors.allocationWrongCustomer(a.documentId()).toException();
        }
        invoice.checkPayment(a.amount());
        return invoice;
    }

    // ---- For other modules

    @Override
    public InvoiceCreated createInvoice(CreateInvoiceCommand c) {
        var invoice = save(null, c.sourceModule(), c.creditChecked(), c.customerCode(), c.invoiceDate(), c.reference(), c.description(),
            c.lines().stream().map(l -> new Input(l.description(), l.incomeAccountCode(), l.quantity(), l.unitPrice(), l.taxCode())).toList());
        return new InvoiceCreated(invoice.getId(), invoice.getNumber(), invoice.getGrossTotal(), invoice.isPosted());
    }

    /** Those waiting for approval included. */
    private List<ArInvoice> unpaid(Customer customer) {
        return store.list(ArInvoice.class, "select i from ArInvoice i where i.customerId = ?1 and i.status in ?2 and i.amountPaid < i.grossTotal", customer.getId(),
            List.of(ApprovalStatus.Pending, ApprovalStatus.Approved));
    }

    @Override
    public CustomerCredit credit(String customerCode) {
        var customer = store.byCode(Customer.class, Rules.code(customerCode));
        if (customer == null) {
            return null;
        }
        var unpaid = unpaid(customer);
        var late = unpaid.stream().filter(i -> i.isPosted() && i.getDueDate().isBefore(BusinessTime.today())).toList();
        return new CustomerCredit(customer.getCreditLimit(), Rules.sum(unpaid, ArInvoice::outstanding), Rules.sum(late, ArInvoice::outstanding),
            late.stream().map(ArInvoice::getDueDate).min(java.util.Comparator.naturalOrder()).orElse(null));
    }

    @Override
    public CustomerInfo customer(String customerCode) {
        var c = store.byCode(Customer.class, Rules.code(customerCode));
        return c == null ? null : new CustomerInfo(c.getCode(), c.getName(), c.getCurrencyCode(), SetupServices.currency(store, c.getCurrencyCode()).isBase(), c.isActive());
    }

    @Override
    public List<Payables.PartyName> customers() {
        return store.list(Customer.class, "select c from Customer c order by c.code").stream().map(c -> new Payables.PartyName(c.getCode(), c.getName(), c.getCurrencyCode(), c.isActive())).toList();
    }

    @Override
    public ExistingInvoice findInvoice(String customerCode, String reference) {
        var invoice = Rules.blank(reference) ? null : store.first(ArInvoice.class,
            "select i from ArInvoice i where i.customerCode = ?1 and i.reference = ?2 order by i.number", Rules.code(customerCode), reference.trim());
        return invoice == null ? null : new ExistingInvoice(invoice.getId(), invoice.getNumber(), invoice.getGrossTotal(), invoice.isPosted(),
            invoice.getStatus() == ApprovalStatus.Rejected);
    }

    @Override
    public void ensureCustomer(String code, String name, String currencyCode, String receivableAccountCode) {
        if (store.byCode(Customer.class, Rules.code(code)) == null) {
            createCustomer(new CreateCustomerRequest(code, name, currencyCode, receivableAccountCode, 0, null, null, null));
        }
    }

    private List<ArInvoice> invoices(String customerCode, boolean openOnly) {
        return store.top(ArInvoice.class, Store.LIST_LIMIT, "select i from ArInvoice i where (?1 = '' or i.customerCode = ?1)"
            + (openOnly ? " and i.journalId is not null and i.amountPaid < i.grossTotal" : "") + " order by i.invoiceDate desc, i.number desc", Rules.code(customerCode));
    }

    private Customer findCustomer(String code) {
        var customer = store.byCode(Customer.class, Rules.code(code));
        if (customer == null) {
            throw LedgerErrors.customerNotFound(code).toException();
        }
        return customer;
    }

    private CustomerDto changeCustomer(String code, Consumer<Customer> change) {
        var customer = findCustomer(code);
        change.accept(customer);
        store.flush();
        return CustomerDto.of(customer);
    }

    private ArInvoice lockInvoice(UUID id) {
        var invoice = store.lock(ArInvoice.class, id);
        if (invoice == null) {
            throw LedgerErrors.invoiceNotFound(id).toException();
        }
        return invoice;
    }

    private ArReceipt lockReceipt(UUID id) {
        var receipt = store.lock(ArReceipt.class, id);
        if (receipt == null) {
            throw LedgerErrors.receiptNotFound(id).toException();
        }
        return receipt;
    }
}
