package com.zen36.ledger.api;

import com.zen36.infrastructure.api.RowImport;
import com.zen36.ledger.application.LedgerDtos;
import org.springframework.web.bind.annotation.RequestParam;
import java.time.LocalDate;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.LedgerDtos.AccountDto;
import com.zen36.ledger.application.LedgerDtos.CreateAccountRequest;
import com.zen36.ledger.application.LedgerDtos.CreateFiscalPeriodRequest;
import com.zen36.ledger.application.LedgerDtos.FiscalPeriodDto;
import com.zen36.ledger.application.LedgerDtos.JournalEntryDto;
import com.zen36.ledger.application.LedgerDtos.PostByRuleRequest;
import com.zen36.ledger.application.LedgerDtos.PostJournalRequest;
import com.zen36.ledger.application.LedgerDtos.ReverseJournalRequest;
import com.zen36.ledger.application.LedgerServices;
import jakarta.validation.Valid;
import java.net.URI;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** Same routes, status codes and permissions as AccountsController, FiscalPeriodsController and JournalsController in .NET. */
public final class LedgerControllers {

    private LedgerControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/accounts")
    public static class Accounts {
        private final LedgerServices ledger;
        private final RowImport rowImport;

        public Accounts(LedgerServices ledger, RowImport rowImport) {
            this.ledger = ledger;
            this.rowImport = rowImport;
        }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<AccountDto> list() { return ledger.listAccounts(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.accounts.edit")
        public AccountDto create(@Valid @RequestBody CreateAccountRequest request) { return ledger.createAccount(request); }

        @PostMapping("/import")
        @RequirePermission("fin.accounts.edit")
        public RowImport.Result importRows(@Valid @RequestBody RowImport.Request<CreateAccountRequest> request) { return rowImport.run(request, ledger::createAccount); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/periods")
    public static class Periods {
        private final LedgerServices ledger;

        public Periods(LedgerServices ledger) { this.ledger = ledger; }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<FiscalPeriodDto> list() { return ledger.listPeriods(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.setup.edit")
        public FiscalPeriodDto create(@Valid @RequestBody CreateFiscalPeriodRequest request) { return ledger.createPeriod(request); }

        @PostMapping("/{id}/close")
        @RequirePermission("fin.periods.close")
        public FiscalPeriodDto close(@PathVariable UUID id) { return ledger.closePeriod(id); }

        @PostMapping("/{id}/reopen")
        @RequirePermission("fin.periods.close")
        public FiscalPeriodDto reopen(@PathVariable UUID id) { return ledger.reopenPeriod(id); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/journals")
    public static class Journals {
        private final LedgerServices ledger;

        public Journals(LedgerServices ledger) { this.ledger = ledger; }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<LedgerDtos.JournalSummaryDto> list(@RequestParam(required = false) LocalDate from, @RequestParam(required = false) LocalDate to,
                                                       @RequestParam(required = false) UUID accountId, @RequestParam(required = false) String search,
                                                       @RequestParam(required = false) Long before, @RequestParam(defaultValue = "50") int take) {
            return ledger.listJournals(from, to, accountId, search, before, take);
        }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.journals.post")
        public JournalEntryDto post(@Valid @RequestBody PostJournalRequest request) { return ledger.postJournal(request); }

        @PostMapping("/by-rule")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.journals.post")
        public JournalEntryDto postByRule(@Valid @RequestBody PostByRuleRequest request) { return ledger.postJournalByRule(request); }

        @GetMapping("/{id}")
        @RequirePermission("fin.accounts.view")
        public JournalEntryDto get(@PathVariable UUID id) { return ledger.getJournal(id); }

        @PostMapping("/{id}/reverse")
        @RequirePermission("fin.journals.reverse")
        public ResponseEntity<JournalEntryDto> reverse(@PathVariable UUID id, @Valid @RequestBody ReverseJournalRequest request) {
            var reversal = ledger.reverseJournal(id, request);
            return ResponseEntity.created(URI.create("/api/v1/ledger/journals/" + reversal.id())).body(reversal);
        }
    }
}
