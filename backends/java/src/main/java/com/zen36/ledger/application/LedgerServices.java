package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.AuditLog;
import com.zen36.ledger.application.LedgerDtos.AccountDto;
import com.zen36.ledger.application.LedgerDtos.CreateAccountRequest;
import com.zen36.ledger.application.LedgerDtos.CreateFiscalPeriodRequest;
import com.zen36.ledger.application.LedgerDtos.FiscalPeriodDto;
import com.zen36.ledger.application.LedgerDtos.JournalEntryDto;
import com.zen36.ledger.application.LedgerDtos.PostJournalRequest;
import com.zen36.ledger.application.LedgerDtos.ReverseJournalRequest;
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
import java.util.List;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Accounts, fiscal periods and journals: the same behaviour as AccountService, FiscalPeriodService and JournalService in .NET. */
@Service
@Transactional
public class LedgerServices {

    private static final String SCHEMA = "ledger";
    private static final String LEDGER_MODULE = "fin";

    private final AccountsRepository accounts;
    private final PeriodsRepository periods;
    private final JournalsRepository journals;
    private final JdbcClient jdbc;
    private final AuditLog audit;

    public LedgerServices(AccountsRepository accounts, PeriodsRepository periods, JournalsRepository journals, JdbcClient jdbc,
                          AuditLog audit) {
        this.accounts = accounts;
        this.periods = periods;
        this.journals = journals;
        this.jdbc = jdbc;
        this.audit = audit;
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
        accounts.saveAndFlush(account);
        audit.created(SCHEMA, account, account.getId(), account.auditValues());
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
        periods.saveAndFlush(period);
        audit.created(SCHEMA, period, period.getId(), period.auditValues());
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
        var before = period.getStatus().ordinal();
        if (close) {
            period.close();
        } else {
            period.reopen();
        }
        periods.saveAndFlush(period);
        audit.modified(SCHEMA, period, period.getId(), java.util.Map.of("Status", before), java.util.Map.of("Status", period.getStatus().ordinal()));
        return FiscalPeriodDto.of(period);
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

        ensurePeriodOpen(request.entryDate());
        var entry = JournalEntry.post(nextNumber(), request.entryDate(), request.reference(), request.description(), specs, LEDGER_MODULE);
        journals.saveAndFlush(entry);
        audit.created(SCHEMA, entry, entry.getId(), entry.auditValues());
        return JournalEntryDto.of(entry);
    }

    public JournalEntryDto reverseJournal(UUID id, ReverseJournalRequest request) {
        var original = journals.findById(id).orElseThrow(LedgerErrors.JOURNAL_NOT_FOUND::toException);
        ensurePeriodOpen(request.entryDate());
        var reversal = original.reverse(nextNumber(), request.entryDate(), request.description());
        journals.saveAndFlush(reversal);
        journals.saveAndFlush(original);
        audit.created(SCHEMA, reversal, reversal.getId(), reversal.auditValues());
        audit.modified(SCHEMA, original, original.getId(), original.reversedAuditValues(false), original.reversedAuditValues(true));
        return JournalEntryDto.of(reversal);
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
