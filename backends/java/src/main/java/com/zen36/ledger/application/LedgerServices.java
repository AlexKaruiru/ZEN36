package com.zen36.ledger.application;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.application.LedgerDtos.AccountDto;
import com.zen36.ledger.application.LedgerDtos.CreateAccountRequest;
import com.zen36.ledger.application.LedgerDtos.CreateFiscalPeriodRequest;
import com.zen36.ledger.application.LedgerDtos.FiscalPeriodDto;
import com.zen36.ledger.application.LedgerDtos.JournalEntryDto;
import com.zen36.ledger.application.LedgerDtos.PostJournalRequest;
import com.zen36.ledger.application.LedgerDtos.ReverseJournalRequest;
import com.zen36.ledger.application.LedgerDtos.PostByRuleRequest;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.domain.Account;
import com.zen36.ledger.domain.FiscalPeriod;
import com.zen36.ledger.domain.JournalEntry;
import com.zen36.ledger.domain.LedgerErrors;
import com.zen36.ledger.infrastructure.AccountsRepository;
import com.zen36.ledger.infrastructure.JournalsRepository;
import com.zen36.ledger.infrastructure.PeriodsRepository;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collection;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Accounts, fiscal periods and the posting engine (every journal goes through {@link #save}): the same behaviour as AccountService, FiscalPeriodService and JournalService in .NET. */
@Service
@Transactional
public class LedgerServices implements PostingService, ChartOfAccounts {

    private static final String LEDGER_MODULE = "fin";

    private final AccountsRepository accounts;
    private final PeriodsRepository periods;
    private final JournalsRepository journals;
    private final JdbcClient jdbc;
    private final Store store;

    public LedgerServices(AccountsRepository accounts, PeriodsRepository periods, JournalsRepository journals, JdbcClient jdbc, Store store) {
        this.accounts = accounts;
        this.periods = periods;
        this.journals = journals;
        this.jdbc = jdbc;
        this.store = store;
    }

    @Transactional(readOnly = true)
    public List<AccountDto> listAccounts() {
        return accounts.findAllByOrderByCodeAsc().stream().map(AccountDto::of).toList();
    }

    public AccountDto createAccount(CreateAccountRequest request) {
        var account = Account.create(request.code(), request.name(), request.type());
        if (accounts.existsByCode(account.getCode())) {
            throw LedgerErrors.accountCodeTaken(account.getCode()).toException();
        }
        store.add(account);
        store.flushOr(LedgerErrors.accountCodeTaken(account.getCode()));
        return AccountDto.of(account);
    }

    @Transactional(readOnly = true)
    public List<FiscalPeriodDto> listPeriods() {
        return periods.findAllByOrderByStartDateAsc().stream().map(FiscalPeriodDto::of).toList();
    }

    public FiscalPeriodDto createPeriod(CreateFiscalPeriodRequest request) {
        var period = FiscalPeriod.create(request.code(), request.startDate(), request.endDate());
        if (periods.existsByCode(period.getCode())) {
            throw LedgerErrors.periodCodeTaken(period.getCode()).toException();
        }
        periods.findFirstByStartDateLessThanEqualAndEndDateGreaterThanEqualOrderByStartDateAsc(period.getEndDate(), period.getStartDate())
            .ifPresent(other -> { throw LedgerErrors.periodOverlaps(other.getCode()).toException(); });
        store.add(period);
        store.flushOr(LedgerErrors.PERIOD_SAVED_CONCURRENTLY);
        return FiscalPeriodDto.of(period);
    }

    public FiscalPeriodDto closePeriod(UUID id) {
        return changePeriod(id, true);
    }

    public FiscalPeriodDto reopenPeriod(UUID id) {
        return changePeriod(id, false);
    }

    private FiscalPeriodDto changePeriod(UUID id, boolean close) {
        var period = periods.findForUpdate(id).orElseThrow(LedgerErrors.PERIOD_NOT_FOUND::toException);
        if (close) {
            period.close();
        } else {
            period.reopen();
        }
        periods.saveAndFlush(period);
        return FiscalPeriodDto.of(period);
    }

    /** Newest first. before: only numbers below it (the next part of a long list). */
    @Transactional(readOnly = true)
    public List<LedgerDtos.JournalSummaryDto> listJournals(LocalDate from, LocalDate to, UUID accountId, String search, Long before, int take) {
        var sql = new StringBuilder("SELECT e.id, e.number, e.entry_date, e.reference, e.description, e.status, (SELECT SUM(l.debit) FROM ledger.journal_lines l"
            + " WHERE l.journal_entry_id = e.id), e.source_module, e.created_by, e.created_at FROM ledger.journal_entries e WHERE true");
        var args = new ArrayList<Object>();
        if (from != null) {
            sql.append(" AND e.entry_date >= ?");
            args.add(from);
        }
        if (to != null) {
            sql.append(" AND e.entry_date <= ?");
            args.add(to);
        }
        if (before != null) {
            sql.append(" AND e.number < ?");
            args.add(before);
        }
        if (accountId != null) {
            sql.append(" AND EXISTS (SELECT 1 FROM ledger.journal_lines l WHERE l.journal_entry_id = e.id AND l.account_id = ?)");
            args.add(accountId);
        }
        if (search != null && !search.isBlank()) {
            var text = search.trim();
            var like = "%" + text.replace("\\", "\\\\").replace("%", "\\%").replace("_", "\\_") + "%";
            sql.append(" AND (e.number = ? OR e.description ILIKE ? OR e.reference ILIKE ?)");
            args.addAll(List.of(text.matches("\\d{1,18}") ? Long.parseLong(text) : -1L, like, like));
        }
        sql.append(" ORDER BY e.number DESC LIMIT ?");
        args.add(Math.clamp(take, 1, 200));
        return jdbc.sql(sql.toString()).params(args).query((rs, n) -> new LedgerDtos.JournalSummaryDto(rs.getObject(1, UUID.class), rs.getLong(2),
            rs.getObject(3, LocalDate.class), rs.getString(4), rs.getString(5), JournalEntry.Status.valueOf(rs.getString(6)), rs.getBigDecimal(7), rs.getString(8),
            rs.getString(9), rs.getObject(10, java.time.OffsetDateTime.class))).list();
    }

    @Transactional(readOnly = true)
    public JournalEntryDto getJournal(UUID id) {
        return JournalEntryDto.of(journals.findById(id).orElseThrow(LedgerErrors.JOURNAL_NOT_FOUND::toException));
    }

    public JournalEntryDto postJournal(PostJournalRequest request) {
        var ids = request.lines().stream().map(LedgerDtos.JournalLineRequest::accountId).distinct().toList();
        var found = accounts.findByIdIn(ids).stream().collect(Collectors.toMap(Account::getId, Function.identity()));
        var specs = new ArrayList<JournalEntry.LineSpec>();
        for (var line : request.lines()) {
            var account = found.get(line.accountId());
            if (account == null) {
                throw LedgerErrors.accountNotFound(line.accountId().toString()).toException();
            }
            if (!account.isActive()) {
                throw LedgerErrors.accountInactive(account.getCode()).toException();
            }
            specs.add(new JournalEntry.LineSpec(account.getId(), account.getCode(), zero(line.debit()), zero(line.credit()), line.memo()));
        }

        return JournalEntryDto.of(save(request.entryDate(), request.reference(), request.description(), specs, LEDGER_MODULE, null));
    }

    public JournalEntryDto postJournalByRule(PostByRuleRequest r) {
        return JournalEntryDto.of(byRule(r.ruleCode(), r.entryDate(), r.reference(), r.description(), r.amounts(), LEDGER_MODULE));
    }

    public JournalEntryDto reverseJournal(UUID id, ReverseJournalRequest request) {
        var original = store.lock(JournalEntry.class, id); // two reversals at once: the second sees "already reversed"
        if (original == null) {
            throw LedgerErrors.JOURNAL_NOT_FOUND.toException();
        }
        ensurePeriodOpen(request.entryDate());
        var reversal = original.reverse(nextNumber(), request.entryDate(), request.description());
        store.add(reversal);
        store.flush();
        return JournalEntryDto.of(reversal);
    }

    // ---- For other modules (contracts)

    @Override
    public PostedJournal post(PostJournalCommand c) {
        var key = c.idempotencyKey() == null || c.idempotencyKey().isBlank() ? null : c.idempotencyKey().trim();
        if (key != null && key.length() > 100) {
            throw LedgerErrors.IDEMPOTENCY_KEY_TOO_LONG.toException();
        }
        var earlier = byKey(key);
        if (earlier == null) {
            earlier = save(c.entryDate(), c.reference(), c.description(), resolve(c.lines()), c.sourceModule(), key);
        }
        return new PostedJournal(earlier.getId(), earlier.getNumber());
    }

    @Override
    public PostedJournal postByRule(PostByRuleCommand c) {
        var entry = byRule(c.ruleCode(), c.entryDate(), c.reference(), c.description(), c.amounts(), c.sourceModule());
        return new PostedJournal(entry.getId(), entry.getNumber());
    }

    @Override
    @Transactional(readOnly = true)
    public List<AccountInfo> activeAccounts() {
        return store.list(Account.class, "select a from Account a where a.isActive = true order by a.code").stream()
            .map(a -> new AccountInfo(a.getCode(), a.getName(), a.getType().name(), true)).toList();
    }

    @Override
    public List<AccountInfo> accounts(Collection<String> codes) {
        return byCodes(codes).values().stream().map(a -> new AccountInfo(a.getCode(), a.getName(), a.getType().name(), a.isActive())).toList();
    }

    private JournalEntry byRule(String ruleCode, LocalDate date, String reference, String description, Map<String, BigDecimal> amounts, String sourceModule) {
        var lines = SetupServices.PostingRules.find(store, ruleCode).apply(amounts).stream()
            .map(l -> new PostingLine(l.accountCode(), l.debit(), l.credit(), l.memo())).toList();
        return save(date, reference, description, resolve(lines), sourceModule, null);
    }

    private Map<String, Account> byCodes(Collection<String> codes) {
        return store.list(Account.class, "select a from Account a where a.code in ?1", codes).stream().collect(Collectors.toMap(Account::getCode, Function.identity()));
    }

    private List<JournalEntry.LineSpec> resolve(List<PostingLine> lines) {
        var found = byCodes(lines.stream().map(PostingLine::accountCode).distinct().toList());
        return lines.stream().map(l -> {
            var account = found.get(l.accountCode());
            if (account == null) {
                throw LedgerErrors.accountNotFound(l.accountCode()).toException();
            }
            if (!account.isActive()) {
                throw LedgerErrors.accountInactive(account.getCode()).toException();
            }
            return new JournalEntry.LineSpec(account.getId(), account.getCode(), zero(l.debit()), zero(l.credit()), l.memo());
        }).toList();
    }

    private JournalEntry byKey(String key) {
        return key == null ? null : store.first(JournalEntry.class, "select j from JournalEntry j where j.idempotencyKey = ?1", key);
    }

    private JournalEntry save(LocalDate date, String reference, String description, List<JournalEntry.LineSpec> specs, String sourceModule, String key) {
        ensurePeriodOpen(date);
        var number = nextNumber();
        // The counter row is locked, so a racing post with the same key has committed by now and its number was not ours.
        if (byKey(key) != null) {
            throw LedgerErrors.IDEMPOTENCY_KEY_USED.toException();
        }
        var entry = JournalEntry.post(number, date, reference, description, specs, sourceModule, key);
        store.add(entry);
        store.flush();
        return entry;
    }

    /** No period, or an open one, may post; a closed one may not. FOR SHARE: a concurrent close waits for this posting. */
    private void ensurePeriodOpen(LocalDate date) {
        jdbc.sql("SELECT code, status FROM ledger.fiscal_periods WHERE start_date <= ? AND end_date >= ? FOR SHARE")
            .params(date, date)
            .query((rs, n) -> new String[] {rs.getString(1), rs.getString(2)})
            .list()
            .stream()
            .filter(p -> "Closed".equals(p[1]))
            .findFirst()
            .ifPresent(p -> { throw LedgerErrors.periodClosed(p[0], date).toException(); });
    }

    /** Gap-free: the counter row stays locked until the transaction ends. */
    private long nextNumber() {
        return jdbc.sql("UPDATE ledger.journal_counters SET last_number = last_number + 1 WHERE id = 1 RETURNING last_number").query(Long.class).single();
    }

    private static BigDecimal zero(BigDecimal value) {
        return value == null ? BigDecimal.ZERO : value;
    }
}
