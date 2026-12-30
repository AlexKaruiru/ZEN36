package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.application.LedgerDtos.ApprovalDecisionRequest;
import com.zen36.ledger.application.TradeCreditDtos.*;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.contracts.TradeNoteBooking;
import com.zen36.ledger.domain.ApBill;
import com.zen36.ledger.domain.ApPayment;
import com.zen36.ledger.domain.ArInvoice;
import com.zen36.ledger.domain.ArReceipt;
import com.zen36.ledger.domain.CreditSource;
import com.zen36.ledger.domain.CreditUse;
import com.zen36.ledger.domain.Currency;
import com.zen36.ledger.domain.Customer;
import com.zen36.ledger.domain.LedgerErrors;
import com.zen36.ledger.domain.OpenDocument;
import com.zen36.ledger.domain.Rules;
import com.zen36.ledger.domain.Supplier;
import com.zen36.ledger.domain.TradeNote;
import com.zen36.ledger.domain.TradeRefund;
import com.zen36.ledger.domain.TradeSide;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Credit notes to customers and debit notes to suppliers, and what happens with credit left over from a receipt, payment or note: used for
 * other invoices or bills, or refunded. TradeNoteService and TradeCreditService in .NET.
 */
@Service
@Transactional
public class TradeCreditService implements TradeNoteBooking {

    private record Party(UUID id, String code, String currencyCode, String controlAccountCode) { }

    private final Store store;
    private final DocumentSupport documents;
    private final ExchangeRates exchange;
    private final PostingService posting;
    private final ApprovalPolicy approvals;

    TradeCreditService(Store store, DocumentSupport documents, ExchangeRates exchange, PostingService posting, ApprovalPolicy approvals) {
        this.store = store;
        this.documents = documents;
        this.exchange = exchange;
        this.posting = posting;
        this.approvals = approvals;
    }

    // ---- Credit and debit notes

    public List<TradeNoteDto> listNotes(TradeSide side, String partyCode, UUID documentId) {
        var jpql = "select n from TradeNote n where n.side = ?1 and (?2 = '' or n.partyCode = ?2)";
        var order = " order by n.date desc, n.number desc";
        var found = documentId == null ? store.top(TradeNote.class, Store.LIST_LIMIT, jpql + order, side, Rules.code(partyCode))
            : store.top(TradeNote.class, Store.LIST_LIMIT, jpql + " and (n.arInvoiceId = ?3 or n.apBillId = ?3)" + order, side, Rules.code(partyCode), documentId);
        return found.stream().map(TradeNoteDto::of).toList();
    }

    public TradeNoteDto getNote(TradeSide side, UUID id) { return TradeNoteDto.of(note(side, id, false)); }

    public TradeNoteDto createNote(TradeSide side, SaveTradeNoteRequest r) { return TradeNoteDto.of(saveNote(side, null, r, null, null, List.of())); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public TradeNoteDto correctNote(TradeSide side, UUID id, SaveTradeNoteRequest r) { return TradeNoteDto.of(saveNote(side, id, r, null, null, List.of())); }

    public TradeNoteDto approveNote(TradeSide side, UUID id, ApprovalDecisionRequest decision) {
        var note = note(side, id, true);
        note.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(note);
        return TradeNoteDto.of(note);
    }

    public TradeNoteDto rejectNote(TradeSide side, UUID id, ApprovalDecisionRequest decision) {
        var note = note(side, id, true);
        note.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return TradeNoteDto.of(note);
    }

    @Override
    public Booked creditInvoice(CreditInvoiceCommand c) {
        return book(TradeSide.Receivable, c.sourceModule(), c.reference(), new SaveTradeNoteRequest(c.customerCode(), c.date(), c.invoiceId(), null, c.description(),
            c.lines().stream().map(l -> new TradeNoteLineRequest(l.description(), l.incomeAccountCode(), l.quantity(), l.unitPrice(), l.taxCode())).toList()), List.of());
    }

    @Override
    public Booked debitBill(DebitBillCommand c) {
        return book(TradeSide.Payable, c.sourceModule(), c.reference(), new SaveTradeNoteRequest(c.supplierCode(), c.date(), c.billId(), null, c.description(),
            c.lines().stream().map(l -> new TradeNoteLineRequest(l.description(), l.expenseAccountCode(), l.quantity(), l.unitPrice(), l.taxCode())).toList()),
            c.lines().stream().map(Payables.Line::baseNet).toList());
    }

    /** The note this module booked under its reference before, or a new one. baseNets: per line, see Payables.Line; empty: none. */
    private Booked book(TradeSide side, String module, String reference, SaveTradeNoteRequest r, List<BigDecimal> baseNets) {
        var earlier = store.first(TradeNote.class, "select n from TradeNote n where n.sourceModule = ?1 and n.reference = ?2", module, reference);
        var note = earlier != null ? earlier : saveNote(side, null, r, module, reference, baseNets);
        return new Booked(note.getId(), note.getNumber(), note.getGrossTotal(), note.isPosted());
    }

    private TradeNote saveNote(TradeSide side, UUID correctId, SaveTradeNoteRequest r, String module, String reference, List<BigDecimal> baseNets) {
        var spec = check(side, r, baseNets);
        var existing = correctId == null ? null : note(side, correctId, true);
        var number = existing != null ? existing.getNumber()
            : side == TradeSide.Receivable ? documents.nextNumber("ar_credit_note", "CN") : documents.nextNumber("ap_debit_note", "DBN");
        var created = TradeNote.create(side, number, spec);
        var note = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush(); // before it can be approved by policy: content changes only while it waits
        } else if (module != null) {
            created.setSource(module, reference);
        }
        approvals.apply(note, TradeNote.recordType(side));
        if (existing == null) {
            store.add(note);
        }
        if (note.isApproved()) {
            post(note);
        }
        store.flush();
        return note;
    }

    private TradeNote.Spec check(TradeSide side, SaveTradeNoteRequest r, List<BigDecimal> baseNets) {
        var party = party(side, r.partyCode());
        var currency = SetupServices.currency(store, party.currencyCode());
        var document = r.documentId() == null ? null : document(side, r.documentId());
        var input = new ArrayList<DocumentSupport.Input>();
        for (var l : r.lines()) {
            input.add(new DocumentSupport.Input(l.description(), l.accountCode(), l.quantity(), l.unitPrice(), l.taxCode(),
                baseNets.isEmpty() || currency.isBase() ? null : baseNets.get(input.size())));
        }
        var lines = documents.priceTakenBack(input, currency);
        return new TradeNote.Spec(party.id(), party.code(), party.currencyCode(), r.date(), document, side == TradeSide.Payable ? r.partyNumber() : null,
            r.description(), lines.stream().map(l -> new TradeNote.LineSpec(l.input().description(), l.input().accountCode(), l.input().quantity(),
                l.input().unitPrice(), l.taxCode(), l.net(), l.tax(), l.input().baseNet())).toList());
    }

    /**
     * The mirror image of an invoice (Dr income and output tax, Cr receivable) or of a bill (Dr payable, Cr expense and input tax), at the
     * rate of the invoice or bill it is for, so that it clears exactly; without one, at the rate of the note's date.
     */
    private void post(TradeNote note) {
        store.flush(); // locking reads rows again
        var side = note.getSide();
        var party = party(side, note.partyCode());
        var base = SetupServices.base(store);
        OpenDocument document = null;
        var settles = BigDecimal.ZERO;
        BigDecimal rate;
        LocalDate rateDate = null;
        if (note.documentId() != null) {
            document = lockDocuments(side, List.of(note.documentId())).getFirst();
            settles = note.settleDocument(document);
            rate = document.getExchangeRate() == null ? BigDecimal.ONE : document.getExchangeRate();
        } else {
            var conversion = exchange.toBase(note.getCurrencyCode(), note.getGrossTotal(), note.date());
            rate = conversion.rate();
            rateDate = conversion.rateDate();
        }
        var takenBack = DocumentSupport.totals();
        for (var line : note.getLines()) {
            documents.add(takenBack, line.getAccountCode(), line.getNet(), line.getBaseNet(), rate, base);
            if (line.getTax().signum() != 0) {
                var tax = documents.tax(line.getTaxCode());
                DocumentSupport.add(takenBack, side == TradeSide.Receivable ? tax.getOutputAccountCode() : tax.getInputAccountCode(), line.getTax(), rate, base);
            }
        }
        var lines = new ArrayList<PostingLine>();
        takenBack.forEach((account, amount) -> {
            if (amount.signum() != 0) {
                lines.add(line(account, signed(side, amount), null));
            }
        });
        lines.add(line(party.controlAccountCode(), signed(side, Rules.sum(takenBack.values(), v -> v)).negate(), note.partyCode() + " " + note.getNumber()));
        var journal = posting.post(new PostJournalCommand(note.date(), note.getNumber(),
            (side == TradeSide.Receivable ? "AR credit" : "AP debit") + " note " + note.getNumber() + " " + note.partyCode(), lines, "fin", null));
        note.markPosted(journal.journalId(), rate, rateDate);
        if (settles.signum() > 0) {
            note.useCredit(settles);
            store.add(CreditUse.forDocument(side, note, document, note.date(), settles, null));
        }
        store.flush();
    }

    // ---- Leftover credit

    /** What is left over from receipts, payments and notes, oldest first. */
    public List<OpenCreditDto> listOpen(TradeSide side, String partyCode) {
        var code = Rules.code(partyCode);
        List<? extends CreditSource> settlements = side == TradeSide.Receivable
            ? store.top(ArReceipt.class, Store.LIST_LIMIT, "select r from ArReceipt r where (?1 = '' or r.customerCode = ?1) and r.journalId is not null"
                + " and (select coalesce(sum(a.amount), 0) from ArReceiptAllocation a where a.parent = r) + r.creditUsed < r.amount order by r.receiptDate", code)
            : store.top(ApPayment.class, Store.LIST_LIMIT, "select p from ApPayment p where (?1 = '' or p.supplierCode = ?1) and p.journalId is not null"
                + " and (select coalesce(sum(a.amount), 0) from ApPaymentAllocation a where a.parent = p) + p.creditUsed < p.amount order by p.paymentDate", code);
        var notes = store.top(TradeNote.class, Store.LIST_LIMIT, "select n from TradeNote n where n.side = ?1 and (?2 = '' or n.partyCode = ?2)"
            + " and n.journalId is not null and n.creditUsed < n.grossTotal order by n.date", side, code);
        return Stream.concat(settlements.stream(), notes.stream()).sorted(Comparator.comparing(CreditSource::date).thenComparing(CreditSource::getNumber))
            .map(OpenCreditDto::of).toList();
    }

    /** What credit was used for: invoices or bills, and refunds. recordId: of any of the records on either end. */
    public List<CreditUseDto> listUses(TradeSide side, String partyCode, UUID recordId) {
        var jpql = "select u from CreditUse u where u.side = ?1 and (?2 = '' or u.partyCode = ?2)";
        var order = " order by u.date desc, u.createdAt desc";
        var found = recordId == null ? store.top(CreditUse.class, Store.LIST_LIMIT, jpql + order, side, Rules.code(partyCode))
            : store.top(CreditUse.class, Store.LIST_LIMIT, jpql + " and (u.arReceiptId = ?3 or u.apPaymentId = ?3 or u.tradeNoteId = ?3 or u.arInvoiceId = ?3"
                + " or u.apBillId = ?3 or u.tradeRefundId = ?3)" + order, side, Rules.code(partyCode), recordId);
        return found.stream().map(CreditUseDto::of).toList();
    }

    public OpenCreditDto use(TradeSide side, UseCreditRequest r) {
        var source = source(side, r.kind(), r.sourceId(), true);
        var party = party(side, source.partyCode());
        var currency = SetupServices.currency(store, source.getCurrencyCode());
        var base = SetupServices.base(store);
        if (r.allocations().stream().anyMatch(a -> !Rules.fits(a.amount(), currency.getDecimalPlaces()))
            || r.allocations().stream().map(CreditAllocationRequest::documentId).distinct().count() != r.allocations().size()) {
            throw LedgerErrors.ALLOCATIONS_INVALID.toException();
        }
        if (r.date().isBefore(source.date())) {
            throw LedgerErrors.dateBefore(source.getNumber(), source.date()).toException();
        }
        var found = lockDocuments(side, r.allocations().stream().map(CreditAllocationRequest::documentId).toList()).stream()
            .collect(Collectors.toMap(OpenDocument::getId, Function.identity()));
        for (var a : r.allocations()) {
            var document = found.get(a.documentId());
            if (document == null) {
                throw missing(side, a.documentId());
            }
            if (!document.partyId().equals(source.partyId())) {
                throw LedgerErrors.documentOfAnotherParty(document.getNumber()).toException();
            }
            if (r.date().isBefore(document.date())) {
                throw LedgerErrors.dateBefore(document.getNumber(), document.date()).toException();
            }
            source.useCredit(a.amount());
            document.applyPayment(a.amount());
            var journal = postDifference(side, party, source, document, r.date(), a.amount(), base);
            store.add(CreditUse.forDocument(side, source, document, r.date(), a.amount(), journal));
        }
        store.flush();
        return OpenCreditDto.of(source);
    }

    /**
     * The credit and the invoice are on the party's account at their own rates; settling one with the other leaves the difference there,
     * which is a realised gain or loss. Null when the rates are the same.
     */
    private UUID postDifference(TradeSide side, Party party, CreditSource source, OpenDocument document, LocalDate date, BigDecimal amount, Currency base) {
        var left = atRate(amount, source.getExchangeRate(), base).subtract(atRate(amount, document.getExchangeRate(), base));
        if (left.signum() == 0) {
            return null;
        }
        var text = source.partyCode() + " " + source.getNumber() + " " + document.getNumber();
        return posting.post(new PostJournalCommand(date, source.getNumber(), "Exchange difference " + text, List.of(
            line(party.controlAccountCode(), signed(side, left), text), line(documents.realisedFxAccount(), signed(side, left).negate(), text)), "fin", null)).journalId();
    }

    // ---- Refunds

    public List<RefundDto> listRefunds(TradeSide side, String partyCode) {
        return store.top(TradeRefund.class, Store.LIST_LIMIT, "select r from TradeRefund r where r.side = ?1 and (?2 = '' or r.partyCode = ?2) order by r.date desc, r.number desc",
            side, Rules.code(partyCode)).stream().map(RefundDto::of).toList();
    }

    public RefundDto getRefund(TradeSide side, UUID id) { return RefundDto.of(refund(side, id, false)); }

    public RefundDto createRefund(TradeSide side, SaveRefundRequest r) { return saveRefund(side, null, r); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public RefundDto correctRefund(TradeSide side, UUID id, SaveRefundRequest r) { return saveRefund(side, id, r); }

    private RefundDto saveRefund(TradeSide side, UUID correctId, SaveRefundRequest r) {
        var source = source(side, r.kind(), r.sourceId(), false);
        var currency = SetupServices.currency(store, source.getCurrencyCode());
        var bank = documents.moneyAccount(r.bankAccountCode());
        var existing = correctId == null ? null : refund(side, correctId, true);
        var number = existing != null ? existing.getNumber()
            : side == TradeSide.Receivable ? documents.nextNumber("ar_refund", "RFC") : documents.nextNumber("ap_refund", "RFS");
        var created = TradeRefund.create(side, number, source, r.date(), r.amount(), currency.getDecimalPlaces(), bank.getCode(), r.reference());
        var refund = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created);
            store.flush();
        }
        approvals.apply(refund, TradeRefund.recordType(side));
        if (existing == null) {
            store.add(refund);
        }
        if (refund.isApproved()) {
            post(refund);
        }
        store.flush();
        return RefundDto.of(refund);
    }

    public RefundDto approveRefund(TradeSide side, UUID id, ApprovalDecisionRequest decision) {
        var refund = refund(side, id, true);
        refund.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(refund);
        return RefundDto.of(refund);
    }

    public RefundDto rejectRefund(TradeSide side, UUID id, ApprovalDecisionRequest decision) {
        var refund = refund(side, id, true);
        refund.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return RefundDto.of(refund);
    }

    /** Dr receivable, Cr bank (or Dr bank, Cr payable): the credit at the rate it came in at, the money at today's, the rest realised FX. */
    private void post(TradeRefund refund) {
        store.flush();
        var side = refund.getSide();
        var source = source(side, refund.sourceKind(), refund.sourceId(), true);
        var party = party(side, refund.getPartyCode());
        var base = SetupServices.base(store);
        source.useCredit(refund.getAmount()); // may have gone to an invoice since the refund was entered
        var conversion = exchange.toBase(refund.getCurrencyCode(), refund.getAmount(), refund.getDate());
        var credit = atRate(refund.getAmount(), source.getExchangeRate(), base);
        var cash = atRate(refund.getAmount(), conversion.rate(), base);
        var text = refund.getPartyCode() + " " + refund.getNumber();
        var lines = new ArrayList<PostingLine>();
        lines.add(line(party.controlAccountCode(), signed(side, credit), text));
        lines.add(line(refund.getBankAccountCode(), signed(side, cash).negate(), text));
        if (credit.compareTo(cash) != 0) {
            lines.add(line(documents.realisedFxAccount(), signed(side, credit.subtract(cash)).negate(), "Realised FX"));
        }
        var journal = posting.post(new PostJournalCommand(refund.getDate(), refund.getNumber(),
            (side == TradeSide.Receivable ? "AR" : "AP") + " refund " + refund.getNumber() + " " + refund.getPartyCode(), lines, "fin", null));
        refund.markPosted(journal.journalId(), conversion.rate(), conversion.rateDate());
        store.add(CreditUse.forRefund(source, refund, journal.journalId()));
        store.flush();
    }

    // ---- Shared

    private static BigDecimal atRate(BigDecimal amount, BigDecimal rate, Currency base) { return base.round(rate == null ? amount : amount.multiply(rate)); }

    private static BigDecimal signed(TradeSide side, BigDecimal amount) { return side.sign() > 0 ? amount : amount.negate(); }

    /** Above 0 is a debit, below 0 a credit. */
    private static PostingLine line(String account, BigDecimal amount, String memo) {
        return new PostingLine(account, amount.max(BigDecimal.ZERO), amount.negate().max(BigDecimal.ZERO), memo);
    }

    private Party party(TradeSide side, String partyCode) {
        var code = Rules.code(partyCode);
        if (side == TradeSide.Receivable) {
            var c = store.byCode(Customer.class, code);
            if (c == null) {
                throw LedgerErrors.customerNotFound(code).toException();
            }
            return new Party(c.getId(), c.getCode(), c.getCurrencyCode(), c.getReceivableAccountCode());
        }
        var s = store.byCode(Supplier.class, code);
        if (s == null) {
            throw LedgerErrors.supplierNotFound(code).toException();
        }
        return new Party(s.getId(), s.getCode(), s.getCurrencyCode(), s.getPayableAccountCode());
    }

    private static RuntimeException missing(TradeSide side, UUID id) {
        return (side == TradeSide.Receivable ? LedgerErrors.invoiceNotFound(id) : LedgerErrors.billNotFound(id)).toException();
    }

    private OpenDocument document(TradeSide side, UUID id) {
        OpenDocument document = side == TradeSide.Receivable ? store.find(ArInvoice.class, id) : store.find(ApBill.class, id);
        if (document == null) {
            throw missing(side, id);
        }
        return document;
    }

    private List<? extends OpenDocument> lockDocuments(TradeSide side, Collection<UUID> ids) {
        return side == TradeSide.Receivable ? store.lockAll(ArInvoice.class, ids) : store.lockAll(ApBill.class, ids);
    }

    private CreditSource source(TradeSide side, CreditSource.Kind kind, UUID id, boolean lock) {
        CreditSource source;
        if (kind == CreditSource.Kind.Note) {
            var note = lock ? store.lock(TradeNote.class, id) : store.find(TradeNote.class, id);
            source = note == null || note.getSide() != side ? null : note;
        } else if (side == TradeSide.Receivable) {
            source = lock ? store.lock(ArReceipt.class, id) : store.find(ArReceipt.class, id);
        } else {
            source = lock ? store.lock(ApPayment.class, id) : store.find(ApPayment.class, id);
        }
        if (source == null) {
            throw LedgerErrors.creditNotFound(id).toException();
        }
        return source;
    }

    private TradeNote note(TradeSide side, UUID id, boolean lock) {
        var note = lock ? store.lock(TradeNote.class, id) : store.find(TradeNote.class, id);
        if (note == null || note.getSide() != side) {
            throw LedgerErrors.noteNotFound(id).toException();
        }
        return note;
    }

    private TradeRefund refund(TradeSide side, UUID id, boolean lock) {
        var refund = lock ? store.lock(TradeRefund.class, id) : store.find(TradeRefund.class, id);
        if (refund == null || refund.getSide() != side) {
            throw LedgerErrors.refundNotFound(id).toException();
        }
        return refund;
    }
}
