package com.zen36.procurement.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.inventory.contracts.StockMovements.AddStockCosts;
import com.zen36.inventory.contracts.StockMovements.CostLine;
import com.zen36.inventory.contracts.StockMovements.Moved;
import com.zen36.inventory.contracts.StockMovements.Source;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.procurement.application.ProcurementDtos.*;
import com.zen36.procurement.domain.*;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.util.HashMap;
import java.util.List;
import java.util.Objects;
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Landed cost: shared here, added to stock by {@link StockMovements#addCosts}, which finds what it already did by the source key. */
@Service
@Transactional
public class LandedCostService {

    private final Store store;
    private final DocumentNumbers numbers;
    private final InventoryCatalog catalog;
    private final StockMovements stock;
    private final ChartOfAccounts chart;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<ProcurementOptions> options;

    LandedCostService(Store store, DocumentNumbers numbers, InventoryCatalog catalog, StockMovements stock, ChartOfAccounts chart, OwnTransaction ownTransaction, ApprovalPolicy approvals,
                      Live<ProcurementOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.catalog = catalog;
        this.stock = stock;
        this.chart = chart;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public List<LandedCostDto> list() {
        return store.top(LandedCost.class, PurchasingService.LIST_LIMIT, "select c from LandedCost c order by c.number desc").stream().map(LandedCostDto::of).toList();
    }

    @Transactional(readOnly = true)
    public LandedCostDto get(UUID id) { return LandedCostDto.of(found(store.find(LandedCost.class, id), id)); }

    /** What each item would cost. Saves nothing. */
    @Transactional(readOnly = true)
    public List<LandedCostItemDto> preview(CreateLandedCostRequest r) { return LandedCostDto.of(make("LC", r)).items(); }

    public LandedCostDto create(CreateLandedCostRequest r) {
        var landed = make(numbers.next("proc", "LC", "LC"), r);
        var shipmentId = store.find(GoodsReceipt.class, r.receiptIds().getFirst()).getShipmentId();
        if (shipmentId != null) {
            store.lock(Shipment.class, shipmentId).checkOpen(); // locked: it may be closed at this moment
        }
        approvals.apply(landed, LandedCost.RECORD_TYPE);
        store.add(landed);
        store.flush();
        postIfApproved(landed);
        return LandedCostDto.of(landed);
    }

    public LandedCostDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, landed -> {
            ApprovalDecisionRequest.approve(landed, decision);
            postIfApproved(landed);
        });
    }

    public LandedCostDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, landed -> ApprovalDecisionRequest.reject(landed, decision)); }

    /** Again, after inventory refused it. */
    public LandedCostDto post(UUID id) {
        return change(id, landed -> {
            if (!landed.isReadyToPost()) {
                throw ProcErrors.notPostable(landed.getNumber()).toException();
            }
            postIfApproved(landed);
        });
    }

    private LandedCost make(String number, CreateLandedCostRequest r) {
        var receipts = r.receiptIds().stream().map(id -> {
            var receipt = store.find(GoodsReceipt.class, id);
            if (receipt == null) {
                throw ProcErrors.receiptNotFound(id).toException();
            }
            return receipt;
        }).toList();
        var back = store.list(PurchaseReturn.class, "select p from PurchaseReturn p where p.receiptId in ?1", r.receiptIds());
        var weights = new HashMap<String, BigDecimal>();
        catalog.items(receipts.stream().flatMap(g -> g.getLines().stream()).map(GoodsReceiptLine::getItemCode).filter(Objects::nonNull).distinct().toList())
            .forEach(i -> weights.put(i.code(), i.weight()));
        var decimals = options.get().amountDecimals();
        return LandedCost.create(number, r.date(), r.reference(), r.notes(), receipts, LandedCost.goods(receipts, back, weights, decimals),
            r.costs().stream().map(c -> new LandedCost.CostInput(c.description(), c.amount(), c.basis(), c.itemCode())).toList(), decimals);
    }

    /** A refusal is kept on the record; {@link #post} tries again. */
    private void postIfApproved(LandedCost landed) {
        if (!landed.isReadyToPost()) {
            return;
        }
        try {
            var added = addCosts(landed);
            landed.markPosted(added.numberOrRefusal(), added.value());
        } catch (DomainException refused) {
            landed.markPostingFailed(refused.error().message());
        }
        store.flush();
    }

    private Moved addCosts(LandedCost landed) {
        var command = new AddStockCosts(new Source(landed.sourceKey(), PurchasingService.SOURCE_MODULE, landed.getVerifiedBy(), landed.getNumber()), landed.getDate(), landed.getWarehouseCode(),
            ProcAccounts.landedCost(chart, options.get()), clean(options.get().soldGoodsCostAccountCode()),
            landed.getItems().stream().filter(i -> i.getShare().signum() > 0).map(i -> new CostLine(i.getItemCode(), i.getQuantity(), i.getShare())).toList());
        return ownTransaction.run(() -> stock.addCosts(command));
    }

    private LandedCostDto change(UUID id, Consumer<LandedCost> work) {
        var landed = found(store.lock(LandedCost.class, id), id);
        work.accept(landed);
        store.flush();
        return LandedCostDto.of(landed);
    }

    private static LandedCost found(LandedCost landed, UUID id) {
        if (landed == null) {
            throw ProcErrors.landedCostNotFound(id).toException();
        }
        return landed;
    }
}
