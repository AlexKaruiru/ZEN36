package com.zen36.sales.application;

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
import com.zen36.ledger.contracts.TradeNoteBooking.CreditInvoiceCommand;
import com.zen36.ledger.contracts.TradeNoteBooking;
import com.zen36.sales.application.SalesDtos.*;
import com.zen36.sales.domain.*;
import com.zen36.sharedkernel.Error.DomainException;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Goods taken back: a credit note through receivables and stock in through inventory. Both find what they already did by the return's own number or key,
 * so booking again after a refusal or a lost save does nothing twice.
 */
@Service
@Transactional
public class SalesReturnService {

    private final Store store;
    private final DocumentNumbers numbers;
    private final TradeNoteBooking notes;
    private final StockMovements stock;
    private final ChartOfAccounts chart;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<SalesOptions> options;

    SalesReturnService(Store store, DocumentNumbers numbers, TradeNoteBooking notes, StockMovements stock, ChartOfAccounts chart, OwnTransaction ownTransaction,
                       ApprovalPolicy approvals, Live<SalesOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.notes = notes;
        this.stock = stock;
        this.chart = chart;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    /** orderId null = all. */
    @Transactional(readOnly = true)
    public List<SalesReturnDto> list(UUID orderId) {
        return store.top(SalesReturn.class, SellingService.LIST_LIMIT, "select r from SalesReturn r where ?1 is null or r.orderId = ?1 order by r.number desc", orderId).stream()
            .map(SalesReturnDto::of).toList();
    }

    @Transactional(readOnly = true)
    public SalesReturnDto get(UUID id) { return SalesReturnDto.of(found(id)); }

    public SalesReturnDto create(CreateSalesReturnRequest r) {
        var delivery = store.find(Delivery.class, r.deliveryId());
        if (delivery == null) {
            throw SalesErrors.deliveryNotFound(r.deliveryId()).toException();
        }
        var order = store.lock(SalesOrder.class, delivery.getOrderId());
        var invoice = r.invoiceId() == null ? null : store.find(SalesInvoice.class, r.invoiceId());
        if (r.invoiceId() != null && (invoice == null || !invoice.getOrderId().equals(order.getId()))) {
            throw SalesErrors.invoiceNotFound(r.invoiceId()).toException();
        }
        var earlier = ofOrder(order);
        if (earlier.stream().anyMatch(e -> !e.isPosted() && e.getStatus() != ApprovalStatus.Rejected)) {
            throw SalesErrors.returnOpen(order.getNumber()).toException();
        }
        var back = SalesReturn.create(numbers.next("sales", "SRT", "SRT"), order, delivery, invoice, r.date(), r.reason(),
            r.lines().stream().map(l -> new LineQuantity(l.lineNo(), l.quantity(), l.toStock())).toList(), posted(earlier));
        approvals.apply(back, SalesReturn.RECORD_TYPE);
        store.add(back);
        store.flush();
        postIfApproved(back, order);
        return SalesReturnDto.of(back);
    }

    public SalesReturnDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, (back, order) -> {
            ApprovalDecisionRequest.approve(back, decision);
            postIfApproved(back, order);
        });
    }

    public SalesReturnDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, (back, order) -> ApprovalDecisionRequest.reject(back, decision)); }

    /** Again, after receivables or inventory refused it. */
    public SalesReturnDto post(UUID id) {
        return change(id, (back, order) -> {
            if (!back.isReadyToPost()) {
                throw SalesErrors.notPostable(back.getNumber()).toException();
            }
            postIfApproved(back, order);
        });
    }

    private void postIfApproved(SalesReturn back, SalesOrder order) {
        if (!back.isReadyToPost()) {
            return;
        }
        var delivery = store.find(Delivery.class, back.getDeliveryId());
        var invoice = back.getInvoiceId() == null ? null : store.find(SalesInvoice.class, back.getInvoiceId());
        back.checkFits(order, delivery, invoice, posted(ofOrder(order)));
        String stockNumber;
        try {
            stockNumber = book(back, order, delivery, invoice);
        } catch (DomainException refused) {
            back.markPostingFailed(refused.error().message());
            store.flush();
            return;
        }
        if (invoice == null) {
            order.takeBack(back.quantities());
        }
        back.markPosted(stockNumber);
        store.flush();
    }

    /** The stock document's number, or null when no stock moved. */
    private String book(SalesReturn back, SalesOrder order, Delivery delivery, SalesInvoice invoice) {
        var stockLines = back.getLines().stream().filter(SalesReturnLine::isToStock).map(l -> new IssueLine(l.getItemCode(), l.getQuantity())).toList();
        var costOfSales = stockLines.isEmpty() ? null : SalesAccounts.costOfSales(chart, options.get());
        var charged = back.getLines().stream().filter(l -> l.getUnitPrice().signum() > 0).toList(); // nothing to credit on what was free
        if (invoice != null && !charged.isEmpty()) {
            var command = new CreditInvoiceCommand(order.getCustomerCode(), invoice.getArInvoiceId(), back.getDate(), back.getNumber(), back.getReason(),
                charged.stream().map(l -> SellingService.invoiceLine(order, l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice())).toList(), SellingService.SOURCE_MODULE);
            var note = ownTransaction.run(() -> notes.creditInvoice(command));
            back.linkCreditNote(note.noteId(), note.number());
        }
        if (stockLines.isEmpty()) {
            return null;
        }
        var command = new ReverseStock(new Source(back.sourceKey(), SellingService.SOURCE_MODULE, back.getVerifiedBy(), back.getNumber()), delivery.sourceKey(), back.getDate(), costOfSales,
            stockLines);
        return ownTransaction.run(() -> stock.takeBack(command)).numberOrRefusal();
    }

    private List<SalesReturn> ofOrder(SalesOrder order) { return store.list(SalesReturn.class, "select r from SalesReturn r where r.orderId = ?1", order.getId()); }

    private static List<SalesReturn> posted(List<SalesReturn> all) { return all.stream().filter(SalesReturn::isPosted).toList(); }

    /** The order first, like everything else that changes what was delivered or invoiced. */
    private SalesReturnDto change(UUID id, BiConsumer<SalesReturn, SalesOrder> work) {
        var order = store.lock(SalesOrder.class, found(id).getOrderId());
        var back = store.lock(SalesReturn.class, id);
        work.accept(back, order);
        store.flush();
        return SalesReturnDto.of(back);
    }

    private SalesReturn found(UUID id) {
        var back = store.find(SalesReturn.class, id);
        if (back == null) {
            throw SalesErrors.returnNotFound(id).toException();
        }
        return back;
    }
}
