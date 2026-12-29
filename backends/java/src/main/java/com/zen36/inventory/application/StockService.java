package com.zen36.inventory.application;


import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.ApprovalPolicy;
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
import com.zen36.sharedkernel.Error;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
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
        return StockDocumentDto.of(save(null, r, null, null));
    }

    /** While it waits for approval. The kind stays, so the permission for the request's kind is the document's. */
    public StockDocumentDto correct(UUID id, CreateStockDocumentRequest r) {
        checkMayEnter(r.kind());
        return StockDocumentDto.of(save(found(store.lock(StockDocument.class, id), id), r, null, null));
    }

    public StockDocumentDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, document -> {
            document.approve(CurrentUser.userName(), decision == null ? null : decision.remarks(), decision == null ? null : decision.changedAt());
            postIfApproved(document);
        });
    }

    public StockDocumentDto reject(UUID id, ApprovalDecisionRequest decision) {
        return change(id, document -> document.reject(CurrentUser.userName(), decision == null ? null : decision.remarks(), decision == null ? null : decision.changedAt()));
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

    // ---- For other modules

    @Override
    public Moved receive(ReceiveStock c) {
        return fromSource(c.source(), new CreateStockDocumentRequest(StockDocumentKind.Receipt, c.date(), c.warehouseCode(), null, c.contraAccountCode(), c.source().reference(),
            "From " + c.source().module(), c.lines().stream().map(l -> new StockDocumentLineRequest(l.itemCode(), l.quantity(), l.unitCost())).toList()), InvAccounts.RECEIPT_SOURCE);
    }

    @Override
    public Moved issue(IssueStock c) {
        return fromSource(c.source(), new CreateStockDocumentRequest(StockDocumentKind.Issue, c.date(), c.warehouseCode(), null, c.contraAccountCode(), c.source().reference(),
            "For " + c.source().module(), c.lines().stream().map(l -> new StockDocumentLineRequest(l.itemCode(), l.quantity(), null)).toList()), InvAccounts.ISSUE_TARGET);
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
        var lines = new ArrayList<StockDocumentLineRequest>();
        for (var line : c.lines()) {
            var before = moved.get(code(line.itemCode()));
            if (before == null || line.quantity().compareTo(before.getQuantity()) > 0) {
                throw InvErrors.SOURCE_INVALID.toException();
            }
            lines.add(new StockDocumentLineRequest(before.getItemCode(), line.quantity(), costOf.apply(before)));
        }
        return fromSource(c.source(), new CreateStockDocumentRequest(kind, c.date(), earlier.getWarehouseCode(), null, c.contraAccountCode(), c.source().reference(),
            note + c.source().module(), lines), contraTypes);
    }

    private Moved fromSource(Source source, CreateStockDocumentRequest r, List<String> contraTypes) {
        if (clean(source.key()) == null || source.key().length() > 100 || clean(source.approvedBy()) == null) {
            throw InvErrors.SOURCE_INVALID.toException();
        }
        var document = bySource(source.key());
        if (document == null) {
            document = save(null, r, source, contraTypes);
        } else if (document.getKind() != r.kind()) {
            throw InvErrors.SOURCE_INVALID.toException();
        } else if (document.isReadyToPost()) {
            document = store.lock(StockDocument.class, document.getId());
            postIfApproved(document);
        }
        return new Moved(document.getId(), document.getNumber(), document.isPosted(), document.getPostingError());
    }

    private StockDocument bySource(String key) { return store.first(StockDocument.class, "select d from StockDocument d where d.sourceKey = ?1", key); }

    // ---- Inside

    /** existing: the waiting document that is corrected, locked; null = a new one. source: the module that already approved it; null = entered here. */
    private StockDocument save(StockDocument existing, CreateStockDocumentRequest r, Source source, List<String> contraTypes) {
        var warehouse = warehouse(r.warehouseCode());
        var to = clean(r.toWarehouseCode()) == null ? null : warehouse(r.toWarehouseCode());
        var items = store.list(Item.class, "select i from Item i where i.code in ?1", r.lines().stream().map(l -> code(l.itemCode())).distinct().toList()).stream()
            .collect(Collectors.toMap(Item::getCode, i -> i));
        var lines = new ArrayList<LineSpec>();
        for (var l : r.lines()) {
            var item = items.get(code(l.itemCode()));
            if (item == null) {
                throw InvErrors.itemNotFound(l.itemCode()).toException();
            }
            lines.add(new LineSpec(item, l.quantity(), l.unitCost()));
        }
        var types = contraTypes != null ? contraTypes : r.kind() == StockDocumentKind.Receipt ? InvAccounts.RECEIPT_SOURCE : r.kind() == StockDocumentKind.Issue ? InvAccounts.ISSUE_TARGET : null;
        if (types != null && clean(r.contraAccountCode()) != null) {
            InvAccounts.CHECKS.check(chart, new Wanted(r.contraAccountCode(), types));
        }
        var number = existing != null ? existing.getNumber() : numbers.next("inv", r.kind().prefix(), r.kind().prefix());
        var entered = StockDocument.create(number, r.kind(), r.date(), warehouse, to, r.contraAccountCode(), r.reference(), r.notes(), lines, source != null);
        if (existing != null) {
            existing.correct(entered, store::flush);
            store.flush(); // before it can be approved by policy: lines change only while it waits
            approvals.apply(existing, r.kind().recordType());
            store.flush();
            postIfApproved(existing);
            return existing;
        }
        if (source == null) {
            approvals.apply(entered, r.kind().recordType());
        } else {
            // Approved in the calling module; its maker/checker trail lives there.
            entered.setSource(source.key());
            entered.autoApprove(source.approvedBy(), "Approved in " + source.module() + " (" + source.reference() + ").");
        }
        store.add(entered);
        if (source == null) {
            store.flush();
        } else {
            store.flushOr(InvErrors.sourceRace(source.key())); // the same source document is being received right now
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
        var warehouseIds = document.getToWarehouseId() == null ? List.of(document.getWarehouseId()) : List.of(document.getWarehouseId(), document.getToWarehouseId());
        // Asked for again: an item read before the lock may have got other accounts since.
        var items = store.list(ItemAccounts.class, "select new com.zen36.inventory.domain.StockPlan$ItemAccounts(i.id, i.code, i.inventoryAccountCode, i.adjustmentAccountCode)"
            + " from Item i where i.id in ?1", itemIds).stream().collect(Collectors.toMap(ItemAccounts::id, i -> i));
        var balances = store.list(StockBalance.class, "select b from StockBalance b where b.itemId in ?1 and b.warehouseId in ?2", itemIds, warehouseIds).stream()
            .collect(Collectors.toMap(b -> new Place(b.getItemId(), b.getWarehouseId()), b -> b));
        var plan = new StockPlan(document, items, balances, options.get().amountDecimals());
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
        store.flush();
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
        };
        if (!CurrentUser.get().has(needed)) {
            throw Error.forbidden("auth.permission_required", "You need the permission " + needed + ".").toException();
        }
    }
}
