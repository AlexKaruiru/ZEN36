package com.zen36.procurement.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.InventoryCatalog.ItemInfo;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.StockMovements.*;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.Payables.CreateBillCommand;
import com.zen36.ledger.contracts.Payables.Line;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.procurement.application.ProcurementDtos.*;
import com.zen36.procurement.domain.*;
import com.zen36.procurement.domain.PurchaseOrder.LineInput;
import com.zen36.procurement.domain.PurchaseOrder.Terms;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Order, receive, invoice. Receipts reach inventory once per receipt (its source key); invoices become bills in payables, found again by the
 * supplier's invoice number with our PI number as reference if our own save was lost. Each of those commits on its own.
 */
// Not yet: requisitions, quotations and tenders, price tolerance and variance, stock orders in foreign currency, landed cost, budget commitments.
@Service
@Transactional
public class PurchasingService {

    static final String SOURCE_MODULE = "proc";
    static final int LIST_LIMIT = 500;

    private final Store store;
    private final DocumentNumbers numbers;
    private final Payables payables;
    private final InventoryCatalog catalog;
    private final StockMovements stock;
    private final ChartOfAccounts chart;
    private final TaxCalculator taxes;
    private final ExchangeRates exchange;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<ProcurementOptions> options;

    PurchasingService(Store store, DocumentNumbers numbers, Payables payables, InventoryCatalog catalog, StockMovements stock, ChartOfAccounts chart, TaxCalculator taxes, ExchangeRates exchange,
                      OwnTransaction ownTransaction, ApprovalPolicy approvals, Live<ProcurementOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.payables = payables;
        this.catalog = catalog;
        this.stock = stock;
        this.chart = chart;
        this.taxes = taxes;
        this.exchange = exchange;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    // ---- Orders

    /** supplierCode, state: null = all. */
    @Transactional(readOnly = true)
    public List<PurchaseOrderDto> listOrders(String supplierCode, OrderState state) {
        return store.top(PurchaseOrder.class, LIST_LIMIT, "select o from PurchaseOrder o where (?1 = '' or o.supplierCode = ?1) and (?2 is null or o.state = ?2) order by o.number desc",
            code(supplierCode), state).stream().map(PurchaseOrderDto::of).toList();
    }

    @Transactional(readOnly = true)
    public PurchaseOrderDto getOrder(UUID id) { return PurchaseOrderDto.of(found(store.find(PurchaseOrder.class, id), id)); }

    public PurchaseOrderDto createOrder(CreatePurchaseOrderRequest r) { return PurchaseOrderDto.of(save(null, r)); }

    /** While it waits for approval, with the same checks as a new one. */
    public PurchaseOrderDto correctOrder(UUID id, CreatePurchaseOrderRequest r) { return PurchaseOrderDto.of(save(id, r)); }

    private PurchaseOrder save(UUID correctId, CreatePurchaseOrderRequest r) {
        var supplier = payables.supplier(r.supplierCode());
        if (supplier == null) {
            throw ProcErrors.supplierNotFound(r.supplierCode()).toException();
        }
        if (!supplier.isActive()) {
            throw ProcErrors.supplierInactive(supplier.code()).toException();
        }
        checkReferences(r);
        var existing = correctId == null ? null : lockOrder(correctId);
        var created = PurchaseOrder.create(existing != null ? existing.getNumber() : numbers.next("proc", "PO", "PO"), supplier,
            new Terms(r.orderDate(), r.expectedDate(), r.warehouseCode(), r.reference(), r.notes(),
                r.lines().stream().map(l -> new LineInput(l.itemCode(), l.expenseAccountCode(), l.description(), l.quantity(), l.unitPrice(), l.taxCode())).toList()),
            options.get().amountDecimals());
        var order = existing != null ? existing : created;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush(); // before it can be approved by policy: lines change only while it waits
        }
        approvals.apply(order, PurchaseOrder.RECORD_TYPE);
        if (existing == null) {
            store.add(order);
        }
        store.flush();
        return order;
    }

    private void checkReferences(CreatePurchaseOrderRequest r) {
        var itemCodes = r.lines().stream().map(l -> code(l.itemCode())).filter(c -> !c.isEmpty()).distinct().toList();
        if (!itemCodes.isEmpty()) {
            var items = catalog.items(itemCodes).stream().collect(Collectors.toMap(ItemInfo::code, i -> i));
            for (var item : itemCodes) {
                if (!items.containsKey(item)) {
                    throw ProcErrors.itemNotFound(item).toException();
                }
                if (!items.get(item).isActive()) {
                    throw ProcErrors.itemInactive(item).toException();
                }
            }
            if (clean(r.warehouseCode()) == null) {
                throw ProcErrors.WAREHOUSE_REQUIRED.toException();
            }
            var warehouse = catalog.warehouse(r.warehouseCode());
            if (warehouse == null || !warehouse.isActive()) {
                throw ProcErrors.warehouseNotFound(r.warehouseCode()).toException();
            }
        }
        ProcAccounts.CHECKS.check(chart, r.lines().stream().filter(l -> clean(l.itemCode()) == null && clean(l.expenseAccountCode()) != null).map(l -> l.expenseAccountCode().trim()).distinct()
            .map(a -> new Wanted(a, ProcAccounts.EXPENSE_OR_ASSET)).toArray(Wanted[]::new));
        r.lines().stream().map(l -> code(l.taxCode())).filter(c -> !c.isEmpty()).distinct().forEach(c -> taxes.calculate(c, new BigDecimal(100), false));
    }

    public PurchaseOrderDto approveOrder(UUID id, ApprovalDecisionRequest decision) { return change(id, o -> ApprovalDecisionRequest.approve(o, decision)); }

    public PurchaseOrderDto rejectOrder(UUID id, ApprovalDecisionRequest decision) { return change(id, o -> ApprovalDecisionRequest.reject(o, decision)); }

    public PurchaseOrderDto closeOrder(UUID id) { return change(id, PurchaseOrder::close); }

    public PurchaseOrderDto cancelOrder(UUID id) { return change(id, PurchaseOrder::cancel); }

    private PurchaseOrderDto change(UUID id, Consumer<PurchaseOrder> work) {
        var order = lockOrder(id);
        work.accept(order);
        store.flush();
        return PurchaseOrderDto.of(order);
    }

    /** Taken first, before its receipts, invoices and returns: whoever changes what was received or invoiced waits here. */
    private PurchaseOrder lockOrder(UUID id) { return found(store.lock(PurchaseOrder.class, id), id); }

    private static PurchaseOrder found(PurchaseOrder order, UUID id) {
        if (order == null) {
            throw ProcErrors.orderNotFound(id).toException();
        }
        return order;
    }

    // ---- Goods receipts

    /** orderId null = all. */
    @Transactional(readOnly = true)
    public List<GoodsReceiptDto> listReceipts(UUID orderId) {
        return store.top(GoodsReceipt.class, LIST_LIMIT, "select r from GoodsReceipt r where ?1 is null or r.orderId = ?1 order by r.number desc", orderId).stream()
            .map(GoodsReceiptDto::of).toList();
    }

    @Transactional(readOnly = true)
    public GoodsReceiptDto getReceipt(UUID id) { return GoodsReceiptDto.of(foundReceipt(id)); }

    public GoodsReceiptDto createReceipt(CreateGoodsReceiptRequest r) {
        var order = lockOrder(r.orderId());
        if (store.first(GoodsReceipt.class, "select r from GoodsReceipt r where r.orderId = ?1 and r.status <> ?2 and r.postedAt is null", order.getId(), ApprovalStatus.Rejected) != null) {
            throw ProcErrors.receiptOpen(order.getNumber()).toException();
        }
        var receipt = GoodsReceipt.create(numbers.next("proc", "GRN", "GRN"), order, r.date(), r.notes(), r.lines().stream().map(l -> new LineQuantity(l.lineNo(), l.quantity())).toList(), batches(r.lines()));
        if (r.shipmentId() != null) {
            receipt.comesWith(ShipmentService.found(store.lock(Shipment.class, r.shipmentId()), r.shipmentId()), order); // locked: it may be closed at this moment
        }
        setRate(receipt, order); // now: the one who enters it can ask for the rate
        stock.checkReceive(receipt.getDate(), stockLines(receipt)); // now: once approved, nobody can correct a batch
        approvals.apply(receipt, GoodsReceipt.RECORD_TYPE);
        store.add(receipt);
        store.flush();
        postIfApproved(receipt, order);
        return GoodsReceiptDto.of(receipt);
    }

    public GoodsReceiptDto approveReceipt(UUID id, ApprovalDecisionRequest decision) {
        return changeReceipt(id, (receipt, order) -> {
            ApprovalDecisionRequest.approve(receipt, decision);
            postIfApproved(receipt, order);
        });
    }

    public GoodsReceiptDto rejectReceipt(UUID id, ApprovalDecisionRequest decision) { return changeReceipt(id, (receipt, order) -> ApprovalDecisionRequest.reject(receipt, decision)); }

    /** Again, after inventory refused it. */
    public GoodsReceiptDto postReceipt(UUID id) {
        return changeReceipt(id, (receipt, order) -> {
            if (!receipt.isReadyToPost()) {
                throw ProcErrors.notPostable(receipt.getNumber()).toException();
            }
            postIfApproved(receipt, order);
        });
    }

    private static List<ReceiveLine> stockLines(GoodsReceipt receipt) {
        return receipt.getLines().stream().filter(l -> l.getItemCode() != null).map(l -> new ReceiveLine(l.getItemCode(), l.getQuantity(), receipt.unitCost(l), l.batches())).toList();
    }

    /** A line that is there twice is refused later. */
    private static Map<Integer, List<ReceivedBatch>> batches(List<GoodsReceiptLineRequest> lines) {
        return lines.stream().filter(l -> l.batches() != null).collect(Collectors.toMap(GoodsReceiptLineRequest::lineNo,
            l -> l.batches().stream().map(b -> new ReceivedBatch(b.batch(), b.expiryDate(), b.quantity())).toList(), (first, again) -> first));
    }

    private void postIfApproved(GoodsReceipt receipt, PurchaseOrder order) {
        if (!receipt.isReadyToPost()) {
            return;
        }
        order.checkReceive(receipt.quantities());
        String stockNumber = null;
        if (receipt.hasStock()) {
            var grni = ProcAccounts.grni(chart, options.get());
            try {
                ownTransaction.run(() -> setRate(receipt, order));
                var command = new ReceiveStock(new Source(receipt.sourceKey(), SOURCE_MODULE, receipt.getVerifiedBy(), receipt.getNumber()), receipt.getDate(),
                    receipt.getWarehouseCode(), grni, stockLines(receipt), order.getSupplierName());
                stockNumber = ownTransaction.run(() -> stock.receive(command)).numberOrRefusal();
            } catch (DomainException refused) {
                receipt.markPostingFailed(refused.error().message());
                store.flush();
                return;
            }
        }
        order.receive(receipt.quantities(), receipt.foreignValues(receipt.quantities(), options.get().amountDecimals()));
        receipt.markPosted(stockNumber);
        store.flush();
    }

    private boolean isForeign(PurchaseOrder order) {
        var supplier = payables.supplier(order.getSupplierCode());
        return supplier != null && !supplier.isBaseCurrency();
    }

    /** Stock is kept in the base currency: foreign goods come in at the rate of the day of the receipt. */
    private GoodsReceipt setRate(GoodsReceipt receipt, PurchaseOrder order) {
        if (receipt.hasStock() && isForeign(order)) {
            var conversion = exchange.toBase(order.getCurrencyCode(), BigDecimal.ONE, receipt.getDate());
            receipt.setRate(conversion.rate(), conversion.rateDate());
        }
        return receipt;
    }

    private GoodsReceiptDto changeReceipt(UUID id, BiConsumer<GoodsReceipt, PurchaseOrder> work) {
        var order = lockOrder(foundReceipt(id).getOrderId());
        var receipt = store.lock(GoodsReceipt.class, id);
        work.accept(receipt, order);
        store.flush();
        return GoodsReceiptDto.of(receipt);
    }

    private GoodsReceipt foundReceipt(UUID id) {
        var receipt = store.find(GoodsReceipt.class, id);
        if (receipt == null) {
            throw ProcErrors.receiptNotFound(id).toException();
        }
        return receipt;
    }

    static List<LineQuantity> quantities(List<ReceiptLineRequest> lines) { return lines.stream().map(l -> new LineQuantity(l.lineNo(), l.quantity())).toList(); }

    // ---- Supplier invoices

    /** orderId null = all. */
    @Transactional(readOnly = true)
    public List<SupplierInvoiceDto> listInvoices(UUID orderId) {
        return store.top(SupplierInvoice.class, LIST_LIMIT, "select i from SupplierInvoice i where ?1 is null or i.orderId = ?1 order by i.number desc", orderId).stream()
            .map(SupplierInvoiceDto::of).toList();
    }

    @Transactional(readOnly = true)
    public SupplierInvoiceDto getInvoice(UUID id) {
        var invoice = store.find(SupplierInvoice.class, id);
        if (invoice == null) {
            throw ProcErrors.invoiceNotFound(id).toException();
        }
        return SupplierInvoiceDto.of(invoice);
    }

    public SupplierInvoiceDto createInvoice(CreateSupplierInvoiceRequest r) {
        var order = lockOrder(r.orderId());
        var number = numbers.next("proc", "PI", "PI");
        var invoice = SupplierInvoice.create(number, order, r.supplierInvoiceNumber(), r.invoiceDate(),
            r.lines().stream().map(l -> new LineQuantity(l.lineNo(), l.quantity(), l.unitPrice())).toList());
        var grni = invoice.getLines().stream().anyMatch(l -> order.line(l.getOrderLineNo()).isStock()) ? ProcAccounts.grni(chart, options.get()) : null;
        // A bill may exist already: ours, if our last save was lost (the same PI number, since the counter rolled back with it), or a real duplicate.
        var existing = payables.findBill(order.getSupplierCode(), invoice.getSupplierInvoiceNumber());
        if (existing != null) {
            if (!number.equals(existing.reference())) {
                throw ProcErrors.billDuplicate(order.getSupplierCode(), invoice.getSupplierInvoiceNumber()).toException();
            }
            invoice.linkBill(existing.billId(), existing.number(), existing.grossTotal());
        } else {
            var foreign = isForeign(order);
            var command = new CreateBillCommand(order.getSupplierCode(), invoice.getSupplierInvoiceNumber(), invoice.getInvoiceDate(), number, "Purchase order " + order.getNumber(),
                invoice.getLines().stream().map(l -> billLine(order, l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice(), grni,
                    foreign && order.line(l.getOrderLineNo()).isStock() ? order.line(l.getOrderLineNo()).valueOf(l.getQuantity(), options.get().amountDecimals()) : null)).toList(), SOURCE_MODULE);
            var bill = ownTransaction.run(() -> payables.createBill(command));
            invoice.linkBill(bill.billId(), bill.number(), bill.grossTotal());
        }
        order.invoice(invoice.quantities(), options.get().amountDecimals());
        store.add(invoice);
        store.flush();
        return SupplierInvoiceDto.of(invoice);
    }

    /** What an order line is on a bill or a debit note: stock clears what the receipt credited, the rest is the line's own expense. baseNet: see Payables.Line. */
    static Line billLine(PurchaseOrder order, int lineNo, BigDecimal quantity, BigDecimal unitPrice, String grni, BigDecimal baseNet) {
        var line = order.line(lineNo);
        return new Line(order.getNumber() + "/" + lineNo + " " + line.getDescription(), line.isStock() ? grni : line.getExpenseAccountCode(), quantity, unitPrice, line.getTaxCode(), baseNet);
    }
}
