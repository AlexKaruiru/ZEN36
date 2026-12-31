package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.application.InventoryDtos.*;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.inventory.domain.*;
import com.zen36.inventory.domain.StockDocument.LineSpec;
import com.zen36.inventory.domain.StockPlan.ItemAccounts;
import com.zen36.inventory.domain.StockPlan.Place;
import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.sharedkernel.Checks;
import com.zen36.sharedkernel.Error;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Stock documents: create, approve, post. Posting takes one module-wide lock, works out values from the current balances, sends the journal to the
 * ledger (idempotency key "inv:&lt;record type&gt;:&lt;id&gt;") and only then moves stock. A ledger refusal is kept on the document; stock does not
 * move and it can be posted again. If stock is short when approving, the approval is refused with the reason.
 */
@Service
@Transactional
public class StockService implements StockMovements {

    /** One at a time: stock posting and changes to items and warehouses, so balances and averages never race. Taken after the document's own lock. */
    static final String POSTING_LOCK = "inv.stock_posting";
    private static final int LIST_LIMIT = 500;

    private final Store store;
    private final DocumentNumbers numbers;
    private final ChartOfAccounts chart;
    private final PostingService posting;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<InventoryOptions> options;

    StockService(Store store, DocumentNumbers numbers, ChartOfAccounts chart, PostingService posting, OwnTransaction ownTransaction, ApprovalPolicy approvals, Live<InventoryOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.chart = chart;
        this.posting = posting;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    /** kind null = all. */
    @Transactional(readOnly = true)
    public List<StockDocumentDto> list(StockDocumentKind kind) {
        var order = " order by d.date desc, d.number desc";
        return (kind == null ? store.top(StockDocument.class, LIST_LIMIT, "select d from StockDocument d" + order)
            : store.top(StockDocument.class, LIST_LIMIT, "select d from StockDocument d where d.kind = ?1" + order, kind)).stream().map(StockDocumentDto::of).toList();
    }

    @Transactional(readOnly = true)
    public StockDocumentDto get(UUID id) { return StockDocumentDto.of(found(store.find(StockDocument.class, id), id)); }

    public StockDocumentDto create(CreateStockDocumentRequest r) {
        checkMayEnter(r.kind());
        return StockDocumentDto.of(save(null, r, null));
    }

    /** While it waits for approval. The kind stays, so the permission for the request's kind is the document's. */
    public StockDocumentDto correct(UUID id, CreateStockDocumentRequest r) {
        checkMayEnter(r.kind());
        return StockDocumentDto.of(save(found(store.lock(StockDocument.class, id), id), r, null));
    }

    public StockDocumentDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, document -> {
            ApprovalDecisionRequest.approve(document, decision);
            postIfApproved(document);
        });
    }

    public StockDocumentDto reject(UUID id, ApprovalDecisionRequest decision) {
        return change(id, document -> ApprovalDecisionRequest.reject(document, decision));
    }

    /** Again, after the ledger refused it. */
    public StockDocumentDto post(UUID id) {
        return change(id, document -> {
            if (!document.isReadyToPost()) {
                throw InvErrors.notPostable(document.getNumber()).toException();
            }
            postIfApproved(document);
        });
    }

    // ---- Goods on the way

    public StockDocumentDto arrive(CreateArrivalRequest r) {
        var transfer = found(store.lock(StockDocument.class, r.transferId()), r.transferId()); // two arrivals at one moment do not both take what is left
        var to = transfer.getToWarehouseCode() == null ? transfer.getWarehouseCode() : transfer.getToWarehouseCode();
        var warehouse = warehouse(clean(r.warehouseCode()) == null ? to : r.warehouseCode());
        var prefix = StockDocumentKind.Arrival.prefix();
        var arrival = StockDocument.arrive(numbers.next("inv", prefix, prefix), r.date(), transfer, warehouse, r.notes(), OnTheWay.of(transfer, arrivals(transfer.getId())),
            r.lines().stream().map(ArrivalLineRequest::toLine).toList());
        approvals.apply(arrival, arrival.getKind().recordType());
        store.add(arrival);
        store.flush();
        postIfApproved(arrival);
        return StockDocumentDto.of(arrival);
    }

    /** Transfers of which goods are still on the way, oldest first. */
    @Transactional(readOnly = true)
    public List<OnTheWayDto> onTheWay() {
        return store.top(StockDocument.class, LIST_LIMIT, "select d from StockDocument d where d.kind = ?1 and d.transitWarehouseId is not null and d.postedAt is not null"
            + " and (select sum(l.quantity) from StockDocumentLine l where l.document = d) > (select coalesce(sum(l.quantity + l.missing), 0) from StockDocumentLine l"
            + " where l.document.reversesId = d.id and l.document.postedAt is not null) order by d.date, d.number", StockDocumentKind.Transfer).stream().map(this::onTheWay).toList();
    }

    /** One transfer, also when everything has arrived. */
    @Transactional(readOnly = true)
    public OnTheWayDto onTheWay(UUID transferId) {
        var transfer = found(store.find(StockDocument.class, transferId), transferId);
        if (!transfer.isTravels() || !transfer.isPosted()) {
            throw InvErrors.notTravelling(transfer.getNumber()).toException();
        }
        return onTheWay(transfer);
    }

    private OnTheWayDto onTheWay(StockDocument transfer) {
        var items = store.list(Item.class, "select i from Item i where i.id in ?1", transfer.getLines().stream().map(StockDocumentLine::getItemId).toList());
        return OnTheWayDto.of(transfer, arrivals(transfer.getId()), items.stream().collect(Collectors.toMap(Item::getId, i -> i)));
    }

    /** All but the rejected ones. */
    private List<StockDocument> arrivals(UUID transferId) {
        return store.list(StockDocument.class, "select d from StockDocument d where d.reversesId = ?1 and d.kind = ?2 and d.status <> ?3 order by d.number", transferId, StockDocumentKind.Arrival,
            ApprovalStatus.Rejected);
    }

    /** Made once, when the first transfer travels. */
    private Warehouse transit() {
        numbers.lock("inv.transit_warehouse");
        var known = store.first(Warehouse.class, "select w from Warehouse w where w.isTransit = true");
        if (known != null) {
            return known;
        }
        var code = "IN-TRANSIT";
        for (var i = 2; store.byCode(Warehouse.class, code) != null; i++) {
            code = "IN-TRANSIT-" + i; // the company has a warehouse of this name
        }
        var transit = Warehouse.transit(code);
        store.add(transit);
        store.flush();
        return transit;
    }

    // ---- For other modules

    /** source: the module that already approved it. reversesId: the document whose goods come back or go back. addedCosts: CostChange only, one for each line. */
    private record Origin(Source source, String party, UUID reversesId, List<String> contraTypes, String soldAccount, List<BigDecimal> addedCosts) {
        Origin(Source source, String party, UUID reversesId, List<String> contraTypes) { this(source, party, reversesId, contraTypes, null, null); }
    }

    @Override
    @Transactional(readOnly = true)
    public void checkReceive(LocalDate date, List<ReceiveLine> lines) {
        var items = items(lines.stream().map(ReceiveLine::itemCode).toList());
        checkExpiry(StockDocumentKind.Receipt, lines.stream().map(l -> {
            var item = items.get(code(l.itemCode()));
            if (item == null) {
                throw InvErrors.itemNotFound(l.itemCode()).toException();
            }
            return new LineSpec(item, l.quantity(), l.unitCost(),
                BatchRules.check(StockDocumentKind.Receipt, date, item.getCode(), item.isTracksBatches(), l.quantity(), quantities(l.batches()), false));
        }).toList());
    }

    private static List<BatchQuantity> quantities(List<ReceivedBatch> batches) {
        return batches == null ? List.of() : batches.stream().map(b -> new BatchQuantity(b.code(), b.expiryDate(), b.quantity())).toList();
    }

    /** Said when it is entered, not only when it is approved: a known batch with another expiry date. */
    private void checkExpiry(StockDocumentKind kind, List<LineSpec> lines) {
        for (var line : lines) {
            if (line.batches() != null && !line.batches().isEmpty()) {
                var known = store.list(StockBatch.class, "select b from StockBatch b where b.itemId = ?1 and b.code in ?2", line.item().getId(),
                    line.batches().stream().map(b -> code(b.code())).toList()).stream().collect(Collectors.toMap(StockBatch::getCode, b -> b));
                line.batches().forEach(b -> BatchRules.checkSameExpiry(kind, line.item().getCode(), b, known.get(code(b.code()))));
            }
        }
    }

    @Override
    public Moved receive(ReceiveStock c) {
        return fromSource(new Origin(c.source(), c.party(), null, InvAccounts.RECEIPT_SOURCE), new CreateStockDocumentRequest(StockDocumentKind.Receipt, c.date(), c.warehouseCode(), null, c.contraAccountCode(), c.source().reference(),
            "From " + c.source().module(), c.lines().stream().map(l -> new StockDocumentLineRequest(l.itemCode(), l.quantity(), l.unitCost(),
                quantities(l.batches()).stream().map(BatchQuantityDto::of).toList())).toList()));
    }

    @Override
    public Moved issue(IssueStock c) {
        return fromSource(new Origin(c.source(), c.party(), null, InvAccounts.ISSUE_TARGET), new CreateStockDocumentRequest(StockDocumentKind.Issue, c.date(), c.warehouseCode(), null, c.contraAccountCode(), c.source().reference(),
            "For " + c.source().module(), c.lines().stream().map(l -> new StockDocumentLineRequest(l.itemCode(), l.quantity(), null, null)).toList()));
    }

    @Override
    public Moved addCosts(AddStockCosts c) {
        if (clean(c.soldAccountCode()) != null) {
            InvAccounts.CHECKS.check(chart, new Wanted(c.soldAccountCode(), InvAccounts.ISSUE_TARGET));
        }
        return fromSource(new Origin(c.source(), null, null, InvAccounts.RECEIPT_SOURCE, c.soldAccountCode(), c.lines().stream().map(CostLine::amount).toList()),
            new CreateStockDocumentRequest(StockDocumentKind.CostChange, c.date(), c.warehouseCode(), null, c.contraAccountCode(), c.source().reference(), "From " + c.source().module(),
                c.lines().stream().map(l -> new StockDocumentLineRequest(l.itemCode(), l.quantity(), null, null)).toList()));
    }

    @Override
    public Moved takeBack(ReverseStock c) {
        return reverse(c, StockDocumentKind.Issue, StockDocumentKind.Receipt, "Returned to ", InvAccounts.ISSUE_TARGET,
            l -> l.getValue().divide(l.getQuantity(), MathContext.DECIMAL128).setScale(6, RoundingMode.HALF_EVEN));
    }

    @Override
    public Moved sendBack(ReverseStock c) {
        return reverse(c, StockDocumentKind.Receipt, StockDocumentKind.Issue, "Sent back by ", InvAccounts.RECEIPT_SOURCE, StockDocumentLine::getUnitCost);
    }

    /** The opposite of an earlier document of the same module, for all or part of its lines, at a cost taken from that document. */
    private Moved reverse(ReverseStock c, StockDocumentKind earlierKind, StockDocumentKind kind, String note, List<String> contraTypes, Function<StockDocumentLine, BigDecimal> costOf) {
        var earlier = bySource(c.earlierKey());
        if (earlier == null || !earlier.isPosted() || earlier.getKind() != earlierKind) {
            throw InvErrors.SOURCE_INVALID.toException();
        }
        var moved = earlier.getLines().stream().collect(Collectors.toMap(StockDocumentLine::getItemCode, l -> l));
        var left = new Left(earlier);
        var lines = new ArrayList<StockDocumentLineRequest>();
        for (var line : c.lines()) {
            var before = moved.get(code(line.itemCode()));
            if (before == null || line.quantity().compareTo(before.getQuantity()) > 0) {
                throw InvErrors.SOURCE_INVALID.toException();
            }
            lines.add(new StockDocumentLineRequest(before.getItemCode(), line.quantity(), costOf.apply(before), left.take(before, line.quantity())));
        }
        return fromSource(new Origin(c.source(), earlier.getParty(), earlier.getId(), contraTypes), new CreateStockDocumentRequest(kind, c.date(), earlier.getWarehouseCode(), null, c.contraAccountCode(), c.source().reference(),
            note + c.source().module(), lines));
    }

    /** What is left to come back, or go back, of the batches of an earlier document. */
    private final class Left {

        private final StockDocument earlier;
        private final Map<String, Item> items;
        /** By item code and batch. */
        private final Map<List<String>, BigDecimal> returned = new HashMap<>();

        Left(StockDocument earlier) {
            this.earlier = earlier;
            items = items(earlier.getLines().stream().map(StockDocumentLine::getItemCode).toList());
            store.list(StockDocument.class, "select d from StockDocument d where d.reversesId = ?1", earlier.getId())
                .forEach(d -> d.getLines().forEach(l -> l.batches().forEach(b -> returned.merge(List.of(l.getItemCode(), b.code()), b.quantity(), BigDecimal::add))));
        }

        /** The batches the line moved in, less what came back or went back before. */
        List<BatchQuantityDto> take(StockDocumentLine before, BigDecimal quantity) {
            var item = items.get(before.getItemCode());
            if (item == null || !item.isTracksBatches()) {
                return List.of();
            }
            var goesBack = earlier.getKind() == StockDocumentKind.Receipt;
            var batches = new ArrayList<BatchQuantityDto>();
            var left = quantity;
            for (var batch : before.batches().reversed()) {
                var take = left.min(batch.quantity().subtract(returned.getOrDefault(List.of(before.getItemCode(), batch.code()), BigDecimal.ZERO)));
                if (goesBack) {
                    take = take.min(held(item, batch.code())); // only what is still here can go back
                }
                if (take.signum() > 0) {
                    batches.add(new BatchQuantityDto(batch.code(), batch.expiryDate(), take));
                    left = left.subtract(take);
                }
            }
            if (left.signum() > 0 && goesBack && !before.batches().isEmpty()) {
                throw InvErrors.batchesGone(item.getCode(), earlier.getWarehouseCode()).toException();
            }
            if (left.signum() > 0 && !goesBack) {
                batches.add(new BatchQuantityDto(StockBatch.UNKNOWN, null, left)); // it went out before the item was kept in batches
            }
            return batches;
        }

        private BigDecimal held(Item item, String batch) {
            return orZero(store.first(BigDecimal.class, "select h.quantity from BatchBalance h join StockBatch b on b.id = h.batchId where b.itemId = ?1 and b.code = ?2 and h.warehouseId = ?3",
                item.getId(), batch, earlier.getWarehouseId()));
        }
    }

    private Moved fromSource(Origin origin, CreateStockDocumentRequest r) {
        var source = origin.source();
        if (clean(source.key()) == null || source.key().length() > 100 || clean(source.approvedBy()) == null) {
            throw InvErrors.SOURCE_INVALID.toException();
        }
        var document = bySource(source.key());
        if (document == null) {
            document = save(null, r, origin);
        } else if (document.getKind() != r.kind()) {
            throw InvErrors.SOURCE_INVALID.toException();
        } else if (document.isReadyToPost()) {
            document = store.lock(StockDocument.class, document.getId());
            postIfApproved(document);
        }
        return new Moved(document.getId(), document.getNumber(), document.isPosted(), document.getPostingError(), document.getTotalValue());
    }

    private StockDocument bySource(String key) { return store.first(StockDocument.class, "select d from StockDocument d where d.sourceKey = ?1", key); }

    // ---- Inside

    /** existing: the waiting document that is corrected, locked; null = a new one. origin: from another module, which already approved it; null = entered here. */
    private StockDocument save(StockDocument existing, CreateStockDocumentRequest r, Origin origin) {
        var warehouse = warehouse(r.warehouseCode());
        var to = clean(r.toWarehouseCode()) == null ? null : warehouse(r.toWarehouseCode());
        var items = items(r.lines().stream().map(StockDocumentLineRequest::itemCode).toList());
        var lines = new ArrayList<LineSpec>();
        for (var i = 0; i < r.lines().size(); i++) {
            var l = r.lines().get(i);
            var item = items.get(code(l.itemCode()));
            if (item == null) {
                throw InvErrors.itemNotFound(l.itemCode()).toException();
            }
            lines.add(new LineSpec(item, l.quantity(), l.unitCost(), l.batches() == null ? List.of() : l.batches().stream().map(BatchQuantityDto::toQuantity).toList(),
                origin == null || origin.addedCosts() == null ? null : origin.addedCosts().get(i)));
        }
        checkExpiry(r.kind(), lines);
        var types = origin != null ? origin.contraTypes() : r.kind() == StockDocumentKind.Receipt ? InvAccounts.RECEIPT_SOURCE : r.kind() == StockDocumentKind.Issue ? InvAccounts.ISSUE_TARGET : null;
        if (types != null && clean(r.contraAccountCode()) != null) {
            InvAccounts.CHECKS.check(chart, new Wanted(r.contraAccountCode(), types));
        }
        var number = existing != null ? existing.getNumber() : numbers.next("inv", r.kind().prefix(), r.kind().prefix());
        var entered = StockDocument.create(number, r.kind(), r.date(), warehouse, to, r.contraAccountCode(), r.reference(), r.notes(), lines, origin != null && origin.reversesId() != null);
        if (r.travels()) {
            entered.travelThrough(transit());
        }
        if (existing != null) {
            existing.correct(entered, store::flush);
            store.flush(); // before it can be approved by policy: lines change only while it waits
            approvals.apply(existing, r.kind().recordType());
            store.flush();
            postIfApproved(existing);
            return existing;
        }
        if (origin == null) {
            approvals.apply(entered, r.kind().recordType());
        } else {
            // Approved in the calling module; its maker/checker trail lives there.
            var source = origin.source();
            entered.setSource(source.key(), origin.party(), origin.reversesId());
            entered.setSoldAccount(origin.soldAccount());
            entered.autoApprove(source.approvedBy(), "Approved in " + source.module() + " (" + source.reference() + ").");
        }
        store.add(entered);
        if (origin == null) {
            store.flush();
        } else {
            store.flushOr(InvErrors.sourceRace(origin.source().key())); // the same source document is being received right now
        }
        postIfApproved(entered);
        return entered;
    }

    /** The document must be locked, or new. The ledger commits on its own; the key makes a retry after a lost save return the same journal. */
    private void postIfApproved(StockDocument document) {
        if (!document.isReadyToPost()) {
            return;
        }
        numbers.lock(POSTING_LOCK);
        var itemIds = document.getLines().stream().map(StockDocumentLine::getItemId).toList();
        var warehouseIds = Stream.of(document.getWarehouseId(), document.getToWarehouseId(), document.getTransitWarehouseId()).filter(Objects::nonNull).toList();
        // Asked for again: an item read before the lock may have got other accounts since.
        var items = store.list(ItemAccounts.class, "select new com.zen36.inventory.domain.StockPlan$ItemAccounts(i.id, i.code, i.inventoryAccountCode, i.adjustmentAccountCode, i.tracksBatches)"
            + " from Item i where i.id in ?1", itemIds).stream().collect(Collectors.toMap(ItemAccounts::id, i -> i));
        var balances = store.list(StockBalance.class, "select b from StockBalance b where b.itemId in ?1 and b.warehouseId in ?2", itemIds, warehouseIds).stream()
            .collect(Collectors.toMap(b -> new Place(b.getItemId(), b.getWarehouseId()), b -> b));
        var plan = new StockPlan(document, items, balances, options.get().amountDecimals(), leftOnTheWay(document));
        var batches = planBatches(document, items, warehouseIds);
        UUID journal = null;
        if (!plan.journalLines().isEmpty()) {
            var type = document.getKind().recordType();
            var command = new PostJournalCommand(document.getDate(), document.getNumber(),
                document.getKind() + " " + document.getNumber() + (document.getReference() == null ? "" : " (" + document.getReference() + ")"),
                plan.journalLines().stream().map(l -> new PostingLine(l.account(), l.debit(), l.credit(), null)).toList(), "inv",
                "inv:" + type + ":" + document.getId().toString().replace("-", ""));
            try {
                journal = ownTransaction.run(() -> posting.post(command)).journalId();
            } catch (DomainException refused) {
                document.markPostingFailed(refused.error().message());
                store.flush();
                return;
            }
        }
        plan.apply(journal, store::add);
        batches.apply(store::add);
        store.flush();
    }

    /** For an arrival: what is there to come in, now that nothing else posts. */
    private List<OnTheWay> leftOnTheWay(StockDocument document) {
        return document.getKind() != StockDocumentKind.Arrival ? List.of()
            : OnTheWay.of(store.find(StockDocument.class, document.getReversesId()), arrivals(document.getReversesId()).stream().filter(StockDocument::isPosted).toList());
    }

    private BatchPlan planBatches(StockDocument document, Map<UUID, ItemAccounts> items, List<UUID> warehouseIds) {
        var inBatches = items.values().stream().filter(ItemAccounts::tracksBatches).map(ItemAccounts::id).toList();
        if (inBatches.isEmpty()) {
            return new BatchPlan(document, items, List.of(), List.of());
        }
        var named = document.getLines().stream().flatMap(l -> l.batches().stream()).map(BatchQuantity::code).distinct().toList();
        var known = store.list(StockBatch.class, "select b from StockBatch b where b.itemId in ?1 and (b.code in ?2"
            + " or exists (select 1 from BatchBalance h where h.batchId = b.id and h.quantity > 0 and h.warehouseId in ?3))", inBatches, named, warehouseIds);
        var held = store.list(BatchBalance.class, "select h from BatchBalance h where h.batchId in ?1 and h.warehouseId in ?2", known.stream().map(StockBatch::getId).toList(), warehouseIds);
        return new BatchPlan(document, items, known, held);
    }

    private Map<String, Item> items(List<String> codes) {
        return store.list(Item.class, "select i from Item i where i.code in ?1", codes.stream().map(Checks::code).distinct().toList()).stream().collect(Collectors.toMap(Item::getCode, i -> i));
    }

    private StockDocumentDto change(UUID id, Consumer<StockDocument> work) {
        var document = found(store.lock(StockDocument.class, id), id);
        work.accept(document);
        store.flush();
        return StockDocumentDto.of(document);
    }

    private Warehouse warehouse(String code) {
        var warehouse = store.byCode(Warehouse.class, code(code));
        if (warehouse == null) {
            throw InvErrors.warehouseNotFound(code).toException();
        }
        return warehouse;
    }

    private static StockDocument found(StockDocument document, UUID id) {
        if (document == null) {
            throw InvErrors.documentNotFound(id).toException();
        }
        return document;
    }

    /** Each kind has its own permission; the route only asks for one of them. */
    private static void checkMayEnter(StockDocumentKind kind) {
        var needed = switch (kind) {
            case Receipt -> "inv.receipts.edit";
            case Issue -> "inv.issues.edit";
            case Transfer -> "inv.transfers.edit";
            case Count -> "inv.counts.edit";
            case CostChange -> throw InvErrors.COST_CHANGE_INVALID.toException();
            case Arrival -> throw InvErrors.TRAVELS_INVALID.toException();
        };
        if (!CurrentUser.get().has(needed)) {
            throw Error.forbidden("auth.permission_required", "You need the permission " + needed + ".").toException();
        }
    }
}
