package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.application.LedgerDtos.*;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.domain.AccountType;
import com.zen36.ledger.domain.BankAccount;
import com.zen36.ledger.domain.BankEntry;
import com.zen36.ledger.domain.BankStatementLine;
import com.zen36.ledger.domain.BankStatementLine.BookLine;
import com.zen36.ledger.domain.LedgerErrors;
import com.zen36.ledger.domain.Rules;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Bank accounts, cash-book entries, statement lines and reconciliation: BankService and BankReconciliationService in .NET. */
@Service
@Transactional
public class BankService {

    private static final String BOOK_LINES = "SELECT l.id, e.number, e.entry_date, e.description, l.debit - l.credit AS amount,"
        + " EXISTS (SELECT 1 FROM ledger.bank_statement_lines m WHERE m.matched_journal_line_id = l.id) AS matched"
        + " FROM ledger.journal_lines l JOIN ledger.journal_entries e ON e.id = l.journal_entry_id JOIN ledger.accounts a ON a.id = l.account_id";

    private final Store store;
    private final JdbcClient jdbc;
    private final DocumentSupport documents;
    private final PostingService posting;
    private final ApprovalPolicy approvals;

    BankService(Store store, JdbcClient jdbc, DocumentSupport documents, PostingService posting, ApprovalPolicy approvals) {
        this.store = store;
        this.jdbc = jdbc;
        this.documents = documents;
        this.posting = posting;
        this.approvals = approvals;
    }

    // ---- Accounts

    public List<BankAccountDto> listAccounts() {
        return store.list(BankAccount.class, "select b from BankAccount b order by b.code").stream().map(BankAccountDto::of).toList();
    }

    public BankAccountDto getAccount(String code) { return BankAccountDto.of(find(code)); }

    public BankAccountDto createAccount(CreateBankAccountRequest r) {
        var bank = BankAccount.create(r.code(), r.name(), r.bankName(), r.accountNumberLast4(), SetupServices.base(store).getCode(), r.glAccountCode());
        if (store.byCode(BankAccount.class, bank.getCode()) != null) {
            throw LedgerErrors.bankCodeTaken(bank.getCode()).toException();
        }
        if (store.first(BankAccount.class, "select b from BankAccount b where b.glAccountCode = ?1", bank.getGlAccountCode()) != null) {
            throw LedgerErrors.bankGlTaken(bank.getGlAccountCode()).toException();
        }
        SetupServices.activeAccount(store, bank.getGlAccountCode(), AccountType.Asset);
        store.add(bank);
        store.flushOr(LedgerErrors.bankCodeTaken(bank.getCode()));
        return BankAccountDto.of(bank);
    }

    public BankAccountDto updateAccount(String code, UpdateBankAccountRequest r) { return change(code, b -> b.update(r.name(), r.bankName(), r.accountNumberLast4())); }

    public BankAccountDto activateAccount(String code) { return change(code, BankAccount::activate); }

    public BankAccountDto deactivateAccount(String code) { return change(code, BankAccount::deactivate); }

    // ---- Entries

    public List<BankEntryDto> listEntries(String bankAccountCode) {
        return store.top(BankEntry.class, Store.LIST_LIMIT, "select e from BankEntry e where ?1 = '' or e.bankAccountCode = ?1 order by e.entryDate desc, e.number desc",
            Rules.code(bankAccountCode)).stream().map(BankEntryDto::of).toList();
    }

    public BankEntryDto getEntry(UUID id) {
        var entry = store.find(BankEntry.class, id);
        if (entry == null) {
            throw LedgerErrors.bankEntryNotFound(id).toException();
        }
        return BankEntryDto.of(entry);
    }

    public BankEntryDto createEntry(CreateBankEntryRequest r) { return save(null, r); }

    /** Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
    public BankEntryDto correctEntry(UUID id, CreateBankEntryRequest r) { return save(id, r); }

    private BankEntryDto save(UUID correctId, CreateBankEntryRequest r) {
        var bank = find(r.bankAccountCode());
        var toBank = r.kind() == BankEntry.Kind.Transfer && !Rules.blank(r.toBankAccountCode()) ? find(r.toBankAccountCode()) : null;
        var currency = SetupServices.currency(store, bank.getCurrencyCode());
        var existing = correctId == null ? null : lockEntry(correctId);
        var created = BankEntry.create(existing == null ? documents.nextNumber("bank_entry", "BNK") : existing.getNumber(), bank, r.kind(), r.entryDate(), r.amount(), currency.getDecimalPlaces(),
            r.counterAccountCode(), toBank, r.description(), r.reference());
        var entry = existing == null ? created : existing;
        if (existing != null) {
            existing.correct(created);
            store.flush();
        }
        approvals.apply(entry, BankEntry.RECORD_TYPE);
        if (existing == null) {
            store.add(entry);
        }
        if (entry.isApproved()) {
            post(entry);
        }
        store.flush();
        return BankEntryDto.of(entry);
    }

    public BankEntryDto approveEntry(UUID id, ApprovalDecisionRequest decision) {
        var entry = lockEntry(id);
        entry.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        post(entry);
        return BankEntryDto.of(entry);
    }

    public BankEntryDto rejectEntry(UUID id, ApprovalDecisionRequest decision) {
        var entry = lockEntry(id);
        entry.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(decision), ApprovalDecisionRequest.seen(decision));
        store.flush();
        return BankEntryDto.of(entry);
    }

    private void post(BankEntry entry) {
        var bank = find(entry.getBankAccountCode()).getGlAccountCode();
        var receipt = entry.getKind() == BankEntry.Kind.Receipt;
        var lines = List.of(
            new PostingLine(receipt ? bank : entry.getCounterAccountCode(), entry.getAmount(), BigDecimal.ZERO, entry.getReference()),
            new PostingLine(receipt ? entry.getCounterAccountCode() : bank, BigDecimal.ZERO, entry.getAmount(), entry.getReference()));
        entry.markPosted(posting.post(new PostJournalCommand(entry.getEntryDate(), entry.getNumber(), entry.getDescription(), lines, "fin", null)).journalId());
        store.flush();
    }

    // ---- Statement and reconciliation

    public List<StatementLineDto> listStatement(String bankAccountCode, boolean unmatchedOnly) {
        return statement(find(bankAccountCode), null, unmatchedOnly).stream().map(StatementLineDto::of).toList();
    }

    public List<StatementLineDto> importStatement(String bankAccountCode, ImportStatementRequest request) {
        var bank = find(bankAccountCode);
        var decimals = SetupServices.currency(store, bank.getCurrencyCode()).getDecimalPlaces();
        var lines = request.lines().stream().map(l -> BankStatementLine.create(bank, l.lineDate(), l.description(), l.reference(), l.amount(), decimals)).toList();
        lines.forEach(store::add);
        store.flush();
        return lines.stream().map(StatementLineDto::of).toList();
    }

    /** Only unmatched lines (e.g. a wrong import) can be deleted. */
    public void deleteStatementLine(UUID id) {
        var line = lockLine(id);
        if (line.isMatched()) {
            throw LedgerErrors.STATEMENT_LINE_ALREADY_MATCHED.toException();
        }
        store.remove(line);
        store.flush();
    }

    public StatementLineDto match(UUID id, UUID journalLineId) {
        var line = lockLine(id);
        var gl = store.find(BankAccount.class, line.getBankAccountId()).getGlAccountCode();
        var book = books(BOOK_LINES + " WHERE l.id = ? AND a.code = ?", journalLineId, gl);
        if (book.isEmpty()) {
            throw LedgerErrors.journalLineNotOnBank(journalLineId, gl).toException();
        }
        if (store.first(BankStatementLine.class, "select s from BankStatementLine s where s.matchedJournalLineId = ?1", journalLineId) != null) {
            throw LedgerErrors.JOURNAL_LINE_ALREADY_MATCHED.toException();
        }
        line.match(book.getFirst());
        store.flushOr(LedgerErrors.JOURNAL_LINE_ALREADY_MATCHED); // two users at once: the unique index refuses the second
        return StatementLineDto.of(line);
    }

    public StatementLineDto unmatch(UUID id) {
        var line = lockLine(id);
        line.unmatch();
        store.flush();
        return StatementLineDto.of(line);
    }

    public AutoMatchDto autoMatch(String bankAccountCode) {
        var bank = find(bankAccountCode);
        var matched = BankStatementLine.autoMatch(statement(bank, null, true), unmatchedBooks(bank, FAR));
        store.flushOr(LedgerErrors.JOURNAL_LINE_ALREADY_MATCHED);
        return new AutoMatchDto(matched);
    }

    public ReconciliationDto reconciliation(String bankAccountCode, LocalDate asOf) {
        var bank = find(bankAccountCode);
        var day = asOf == null ? BusinessTime.today() : asOf;
        var bookBalance = jdbc.sql("SELECT COALESCE(SUM(l.debit - l.credit), 0) FROM ledger.journal_lines l JOIN ledger.journal_entries e ON e.id = l.journal_entry_id"
            + " JOIN ledger.accounts a ON a.id = l.account_id WHERE a.code = ? AND e.entry_date <= ?").params(bank.getGlAccountCode(), day).query(BigDecimal.class).single();
        var statementBalance = Rules.sum(statement(bank, day, false), BankStatementLine::getAmount);
        var openBook = unmatchedBooks(bank, day);
        var openStatement = statement(bank, day, true);
        var unmatchedBook = Rules.sum(openBook, BookLine::amount);
        var unmatchedStatement = Rules.sum(openStatement, BankStatementLine::getAmount);
        return new ReconciliationDto(bank.getCode(), day, bookBalance, statementBalance, unmatchedBook, unmatchedStatement,
            bookBalance.subtract(statementBalance.add(unmatchedBook).subtract(unmatchedStatement)), openBook, openStatement.stream().map(StatementLineDto::of).toList());
    }

    private static final LocalDate FAR = LocalDate.of(9999, 12, 31);

    private List<BookLine> unmatchedBooks(BankAccount bank, LocalDate asOf) {
        return books(BOOK_LINES + " WHERE a.code = ? AND e.entry_date <= ? AND NOT EXISTS (SELECT 1 FROM ledger.bank_statement_lines s WHERE s.matched_journal_line_id = l.id AND s.line_date <= ?)"
            + " ORDER BY e.entry_date, e.number", bank.getGlAccountCode(), asOf, asOf);
    }

    private List<BookLine> books(String sql, Object... args) {
        return jdbc.sql(sql).params(args).query((rs, n) -> new BookLine(rs.getObject(1, UUID.class), rs.getLong(2), rs.getObject(3, LocalDate.class), rs.getString(4),
            rs.getBigDecimal(5), rs.getBoolean(6))).list();
    }

    private List<BankStatementLine> statement(BankAccount bank, LocalDate asOf, boolean unmatchedOnly) {
        return store.list(BankStatementLine.class, "select l from BankStatementLine l where l.bankAccountId = ?1 and l.lineDate <= ?2"
            + (unmatchedOnly ? " and (l.matchedJournalLineId is null or exists (select 1 from JournalLine j where j.id = l.matchedJournalLineId and j.journalEntry.entryDate > ?2))" : "") + " order by l.lineDate, l.id", bank.getId(), asOf == null ? FAR : asOf);
    }

    private BankAccount find(String code) {
        var bank = store.byCode(BankAccount.class, Rules.code(code));
        if (bank == null) {
            throw LedgerErrors.bankNotFound(code).toException();
        }
        return bank;
    }

    private BankAccountDto change(String code, Consumer<BankAccount> change) {
        var bank = find(code);
        change.accept(bank);
        store.flush();
        return BankAccountDto.of(bank);
    }

    private BankEntry lockEntry(UUID id) {
        var entry = store.lock(BankEntry.class, id);
        if (entry == null) {
            throw LedgerErrors.bankEntryNotFound(id).toException();
        }
        return entry;
    }

    private BankStatementLine lockLine(UUID id) {
        var line = store.lock(BankStatementLine.class, id);
        if (line == null) {
            throw LedgerErrors.statementLineNotFound(id).toException();
        }
        return line;
    }
}
