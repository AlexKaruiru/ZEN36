package com.zen36.procurement.application;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.StockMovements.*;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.TradeNoteBooking.DebitBillCommand;
import com.zen36.ledger.contracts.TradeNoteBooking;
import com.zen36.procurement.application.ProcurementDtos.*;
import com.zen36.procurement.domain.*;
import com.zen36.sharedkernel.Error.DomainException;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Goods sent back: stock out through inventory and a debit note through payables. Both find what they already did by the return's own key or number,
 * so booking again after a refusal or a lost save does nothing twice.
 */
@Service
@Transactional
public class PurchaseReturnService {

    private final Store store;
    private final DocumentNumbers numbers;
    private final TradeNoteBooking notes;
    private final Payables payables;
    private final StockMovements stock;
    private final ChartOfAccounts chart;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<ProcurementOptions> options;

    PurchaseReturnService(Store store, DocumentNumbers numbers, TradeNoteBooking notes, Payables payables, StockMovements stock, ChartOfAccounts chart, OwnTransaction ownTransaction,
                          ApprovalPolicy approvals, Live<ProcurementOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.notes = notes;
        this.payables = payables;
        this.stock = stock;
        this.chart = chart;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    /** orderId null = all. */
    @Transactional(readOnly = true)
    public List<PurchaseReturnDto> list(UUID orderId) {
        return store.top(PurchaseReturn.class, PurchasingService.LIST_LIMIT, "select r from PurchaseReturn r where ?1 is null or r.orderId = ?1 order by r.number desc", orderId).stream()
            .map(PurchaseReturnDto::of).toList();
    }

    @Transactional(readOnly = true)
    public PurchaseReturnDto get(UUID id) { return PurchaseReturnDto.of(found(id)); }

    public PurchaseReturnDto create(CreatePurchaseReturnRequest r) {
        var receipt = store.find(GoodsReceipt.class, r.receiptId());
        if (receipt == null) {
            throw ProcErrors.receiptNotFound(r.receiptId()).toException();
        }
        var order = store.lock(PurchaseOrder.class, receipt.getOrderId());
        var invoice = r.invoiceId() == null ? null : store.find(SupplierInvoice.class, r.invoiceId());
        if (r.invoiceId() != null && (invoice == null || !invoice.getOrderId().equals(order.getId()))) {
            throw ProcErrors.invoiceNotFound(r.invoiceId()).toException();
        }
        var earlier = ofOrder(order);
        if (earlier.stream().anyMatch(e -> !e.isPosted() && e.getStatus() != ApprovalStatus.Rejected)) {
            throw ProcErrors.returnOpen(order.getNumber()).toException();
        }
        var back = PurchaseReturn.create(numbers.next("proc", "PRT", "PRT"), order, receipt, invoice, r.date(), r.reason(), PurchasingService.quantities(r.lines()), posted(earlier));
        approvals.apply(back, PurchaseReturn.RECORD_TYPE);
        store.add(back);
        store.flush();
        postIfApproved(back, order);
        return PurchaseReturnDto.of(back);
    }

    public PurchaseReturnDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, (back, order) -> {
            ApprovalDecisionRequest.approve(back, decision);
            postIfApproved(back, order);
        });
    }

    public PurchaseReturnDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, (back, order) -> ApprovalDecisionRequest.reject(back, decision)); }

    /** Again, after inventory or payables refused it. */
    public PurchaseReturnDto post(UUID id) {
        return change(id, (back, order) -> {
            if (!back.isReadyToPost()) {
                throw ProcErrors.notPostable(back.getNumber()).toException();
            }
            postIfApproved(back, order);
        });
    }

    private void postIfApproved(PurchaseReturn back, PurchaseOrder order) {
        if (!back.isReadyToPost()) {
            return;
        }
        var receipt = store.find(GoodsReceipt.class, back.getReceiptId());
        var invoice = back.getInvoiceId() == null ? null : store.find(SupplierInvoice.class, back.getInvoiceId());
        back.checkFits(order, receipt, invoice, posted(ofOrder(order)));
        String stockNumber;
        try {
            stockNumber = book(back, order, receipt, invoice);
        } catch (DomainException refused) {
            back.markPostingFailed(refused.error().message());
            store.flush();
            return;
        }
        if (invoice == null) {
            order.sendBack(back.quantities(), receipt.foreignValues(back.quantities(), options.get().amountDecimals()));
        }
        back.markPosted(stockNumber);
        store.flush();
    }

    /** The stock document's number, or null when no stock moved. */
    private String book(PurchaseReturn back, PurchaseOrder order, GoodsReceipt receipt, SupplierInvoice invoice) {
        // First what can be refused for good reasons, before any goods are counted out.
        if (invoice != null) {
            var bill = payables.findBill(order.getSupplierCode(), invoice.getSupplierInvoiceNumber());
            if (bill == null || !bill.posted()) {
                throw ProcErrors.billNotPosted(invoice.getBillNumber()).toException();
            }
        }
        var stockLines = back.getLines().stream().filter(l -> l.getItemCode() != null).map(l -> new IssueLine(l.getItemCode(), l.getQuantity())).toList();
        var grni = stockLines.isEmpty() ? null : ProcAccounts.grni(chart, options.get());
        String stockNumber = null;
        if (!stockLines.isEmpty()) {
            var command = new ReverseStock(new Source(back.sourceKey(), PurchasingService.SOURCE_MODULE, back.getVerifiedBy(), back.getNumber()), receipt.sourceKey(), back.getDate(), grni,
                stockLines);
            stockNumber = ownTransaction.run(() -> stock.sendBack(command)).numberOrRefusal();
        }
        var charged = back.getLines().stream().filter(l -> l.getUnitPrice().signum() > 0).toList(); // nothing to debit on what was free
        if (invoice != null && !charged.isEmpty()) {
            var values = receipt.foreignValues(back.quantities(), options.get().amountDecimals()); // what the stock gave back to that account
            var command = new DebitBillCommand(order.getSupplierCode(), invoice.getBillId(), back.getDate(), back.getNumber(), back.getReason(),
                charged.stream().map(l -> PurchasingService.billLine(order, l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice(), grni, values.get(l.getOrderLineNo()))).toList(), PurchasingService.SOURCE_MODULE);
            var note = ownTransaction.run(() -> notes.debitBill(command));
            back.linkDebitNote(note.noteId(), note.number());
        }
        return stockNumber;
    }

    private List<PurchaseReturn> ofOrder(PurchaseOrder order) { return store.list(PurchaseReturn.class, "select r from PurchaseReturn r where r.orderId = ?1", order.getId()); }

    private static List<PurchaseReturn> posted(List<PurchaseReturn> all) { return all.stream().filter(PurchaseReturn::isPosted).toList(); }

    /** The order first, like everything else that changes what was received or invoiced. */
    private PurchaseReturnDto change(UUID id, BiConsumer<PurchaseReturn, PurchaseOrder> work) {
        var order = store.lock(PurchaseOrder.class, found(id).getOrderId());
        var back = store.lock(PurchaseReturn.class, id);
        work.accept(back, order);
        store.flush();
        return PurchaseReturnDto.of(back);
    }

    private PurchaseReturn found(UUID id) {
        var back = store.find(PurchaseReturn.class, id);
        if (back == null) {
            throw ProcErrors.returnNotFound(id).toException();
        }
        return back;
    }
}
