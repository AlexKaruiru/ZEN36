package com.zen36.ledger.api;

import org.springframework.web.bind.annotation.PutMapping;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.BankService;
import com.zen36.ledger.application.LedgerDtos.*;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** Bank accounts, entries, statement lines and reconciliation: same routes, status codes and permissions as in .NET. */
public final class BankControllers {

    private BankControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/bank/accounts")
    public static class BankAccounts {

        private final BankService bank;

        public BankAccounts(BankService bank) { this.bank = bank; }

        @GetMapping
        @RequirePermission("fin.bank.view")
        public List<BankAccountDto> list() { return bank.listAccounts(); }

        @GetMapping("/{code}")
        @RequirePermission("fin.bank.view")
        public BankAccountDto get(@PathVariable String code) { return bank.getAccount(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.bank.edit")
        public BankAccountDto create(@Valid @RequestBody CreateBankAccountRequest request) { return bank.createAccount(request); }

        @PutMapping("/{code}")
        @RequirePermission("fin.bank.edit")
        public BankAccountDto update(@PathVariable String code, @Valid @RequestBody UpdateBankAccountRequest request) { return bank.updateAccount(code, request); }

        @PostMapping("/{code}/activate")
        @RequirePermission("fin.bank.edit")
        public BankAccountDto activate(@PathVariable String code) { return bank.activateAccount(code); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("fin.bank.edit")
        public BankAccountDto deactivate(@PathVariable String code) { return bank.deactivateAccount(code); }

        @GetMapping("/{code}/statement-lines")
        @RequirePermission("fin.bank.view")
        public List<StatementLineDto> statement(@PathVariable String code, @RequestParam(defaultValue = "false") boolean unmatchedOnly) { return bank.listStatement(code, unmatchedOnly); }

        @PostMapping("/{code}/statement-lines")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.bank.edit")
        public List<StatementLineDto> importLines(@PathVariable String code, @Valid @RequestBody ImportStatementRequest request) { return bank.importStatement(code, request); }

        @PostMapping("/{code}/auto-match")
        @RequirePermission("fin.bank.edit")
        public AutoMatchDto autoMatch(@PathVariable String code) { return bank.autoMatch(code); }

        @GetMapping("/{code}/reconciliation")
        @RequirePermission("fin.bank.view")
        public ReconciliationDto reconciliation(@PathVariable String code, @RequestParam(required = false) LocalDate asOf) { return bank.reconciliation(code, asOf); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/bank/entries")
    public static class BankEntries {

        private final BankService bank;

        public BankEntries(BankService bank) { this.bank = bank; }

        @GetMapping
        @RequirePermission("fin.bank.view")
        public List<BankEntryDto> list(@RequestParam(required = false) String bankAccount) { return bank.listEntries(bankAccount); }

        @GetMapping("/{id}")
        @RequirePermission("fin.bank.view")
        public BankEntryDto get(@PathVariable UUID id) { return bank.getEntry(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.bank.edit")
        public BankEntryDto create(@Valid @RequestBody CreateBankEntryRequest request) { return bank.createEntry(request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.bank.edit")
        public BankEntryDto correct(@PathVariable UUID id, @Valid @RequestBody CreateBankEntryRequest request) { return bank.correctEntry(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.bank.approve")
        public BankEntryDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return bank.approveEntry(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.bank.approve")
        public BankEntryDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return bank.rejectEntry(id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/bank/statement-lines")
    public static class BankStatementLines {

        private final BankService bank;

        public BankStatementLines(BankService bank) { this.bank = bank; }

        @PostMapping("/{id}/match")
        @RequirePermission("fin.bank.edit")
        public StatementLineDto match(@PathVariable UUID id, @Valid @RequestBody MatchRequest request) { return bank.match(id, request.journalLineId()); }

        @PostMapping("/{id}/unmatch")
        @RequirePermission("fin.bank.edit")
        public StatementLineDto unmatch(@PathVariable UUID id) { return bank.unmatch(id); }

        @DeleteMapping("/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("fin.bank.edit")
        public void delete(@PathVariable UUID id) { bank.deleteStatementLine(id); }
    }
}
