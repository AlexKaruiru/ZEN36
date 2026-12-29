package com.zen36.fixedassets.application;


import com.zen36.fixedassets.application.FixedAssetDtos.ApprovalDecisionRequest;
import com.zen36.fixedassets.domain.*;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.sharedkernel.Error.DomainException;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Component;

/** What every fixed-assets document shares: numbers, account checks, "is something else open", deciding on it and posting it (FaPoster in .NET). */
@Component
class FaSupport {

    /** Where an asset's cost comes from: bank, payables, or an equity/clearing account for take-on. */
    static final List<String> FUNDING = List.of("Asset", "Liability", "Equity");
    static final List<String> ASSET = List.of("Asset");
    static final List<String> EXPENSE = List.of("Expense");
    /** Revaluation reserve. */
    static final List<String> EQUITY = List.of("Equity");
    static final List<String> INCOME_OR_EXPENSE = List.of("Income", "Expense");

    /** An account and the types it may have. */
    record Wanted(String code, List<String> types) { }

    private final Store store;
    private final DocumentNumbers numbers;
    private final ChartOfAccounts chart;
    private final PostingService posting;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<FixedAssetsOptions> options;

    FaSupport(Store store, DocumentNumbers numbers, ChartOfAccounts chart, PostingService posting, OwnTransaction ownTransaction, ApprovalPolicy approvals, Live<FixedAssetsOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.chart = chart;
        this.posting = posting;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    int decimals() { return options.get().amountDecimals(); }

    String nextNumber(String series, String prefix) { return numbers.next("fa", series, prefix); }

    /** Taken by run, disposal and adjustment creation, so none starts while another is open. */
    void lockChanges() { numbers.lock("fa.runs_and_disposals"); }

    /** Each code must exist in the chart of accounts, be active and be one of the allowed types. */
    void checkAccounts(Wanted... wanted) {
        var found = chart.accounts(java.util.Arrays.stream(wanted).map(w -> w.code().trim()).distinct().toList());
        for (var w : wanted) {
            var account = found.stream().filter(a -> a.code().equals(w.code().trim())).findFirst().orElseThrow(() -> FaErrors.accountNotFound(w.code()).toException());
            if (!account.isActive()) {
                throw FaErrors.accountInactive(w.code()).toException();
            }
            if (!w.types().contains(account.type())) {
                throw FaErrors.accountWrongType(w.code(), String.join(" or ", w.types())).toException();
            }
        }
    }

    /** Not rejected and not yet posted; for one asset, or any when assetId is null (runs have no asset). */
    boolean anyOpen(Class<? extends FaDocument> type, UUID assetId) {
        var open = "select e from " + type.getSimpleName() + " e where e.journalId is null and e.status <> ?1";
        return (assetId == null ? store.first(type, open, ApprovalStatus.Rejected) : store.first(type, open + " and e.assetId = ?2", ApprovalStatus.Rejected, assetId)) != null;
    }

    /** The asset locked for a change of its value: no run may be open. */
    FixedAsset assetForChange(UUID id) {
        lockChanges();
        if (anyOpen(DepreciationRun.class, null)) {
            throw FaErrors.RUN_PENDING.toException();
        }
        return lockAsset(id);
    }

    FixedAsset lockAsset(UUID id) {
        var asset = store.lock(FixedAsset.class, id);
        if (asset == null) {
            throw FaErrors.assetNotFound(id).toException();
        }
        return asset;
    }

    /** Saves a new or corrected document; approved at once when no approval is needed. */
    void save(FaDocument document, String recordType) {
        if (document.isNew()) {
            approvals.apply(document, recordType);
            store.add(document);
        } else {
            store.flush();
            approvals.apply(document, recordType);
        }
        store.flush();
    }

    static void approve(FaDocument document, ApprovalDecisionRequest decision) { document.approve(CurrentUser.userName(), decision == null ? null : decision.remarks()); }

    static void reject(FaDocument document, ApprovalDecisionRequest decision) { document.reject(CurrentUser.userName(), decision == null ? null : decision.remarks()); }

    /**
     * Sends an approved document to the ledger and applies its effects; does nothing when it is not approved. The document (and any asset it
     * changes) must be locked. The ledger commits on its own; the idempotency key makes a retry after a lost save return the same journal, so
     * effects are applied once. A refusal is kept on the document (postingError), so that it can be posted again.
     */
    void postIfApproved(FaDocument document, String recordType, LocalDate date, String description, List<JournalLine> lines, Runnable effects) {
        if (!document.isReadyToPost()) {
            return;
        }
        var command = new PostJournalCommand(date, document.getNumber(), description, lines.stream().map(l -> new PostingLine(l.account(), l.debit(), l.credit(), null)).toList(),
            "fa", "fa:" + recordType + ":" + document.getId().toString().replace("-", ""));
        UUID journal;
        try {
            journal = ownTransaction.run(() -> posting.post(command)).journalId();
        } catch (DomainException refused) {
            document.markPostingFailed(refused.error().message());
            store.flush();
            return;
        }
        document.markPosted(journal);
        effects.run();
        store.flush();
    }

    static void checkReadyToPost(FaDocument document) {
        if (!document.isReadyToPost()) {
            throw FaErrors.notPostable(document.getNumber()).toException();
        }
    }
}
