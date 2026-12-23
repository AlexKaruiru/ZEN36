package com.zen36.ledger.api;

import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.LedgerDtos.*;
import com.zen36.ledger.application.ReportingServices;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** Budgets, financial statements and year-end close: same routes, status codes and permissions as in .NET. */
public final class ReportingControllers {

    private ReportingControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/budgets")
    public static class Budgets {

        private final ReportingServices.Budgets budgets;

        public Budgets(ReportingServices.Budgets budgets) { this.budgets = budgets; }

        @GetMapping
        @RequirePermission("fin.budgets.view")
        public List<BudgetDto> list() { return budgets.list(); }

        @GetMapping("/{code}")
        @RequirePermission("fin.budgets.view")
        public BudgetDto get(@PathVariable String code) { return budgets.get(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.budgets.edit")
        public BudgetDto create(@Valid @RequestBody CreateBudgetRequest request) { return budgets.create(request); }

        @PutMapping("/{code}")
        @RequirePermission("fin.budgets.edit")
        public BudgetDto update(@PathVariable String code, @Valid @RequestBody UpdateBudgetRequest request) { return budgets.update(code, request); }

        @PostMapping("/{code}/approve")
        @RequirePermission("fin.budgets.approve")
        public BudgetDto approve(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return budgets.approve(code, decision); }

        @PostMapping("/{code}/reject")
        @RequirePermission("fin.budgets.approve")
        public BudgetDto reject(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return budgets.reject(code, decision); }

        @PostMapping("/{code}/return")
        @RequirePermission("fin.budgets.approve")
        public BudgetDto sendBack(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return budgets.sendBack(code, decision); }

        @GetMapping("/{code}/vs-actual")
        @RequirePermission("fin.budgets.view")
        public BudgetVsActualDto vsActual(@PathVariable String code, @RequestParam(required = false) LocalDate from, @RequestParam(required = false) LocalDate to) { return budgets.vsActual(code, from, to); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger")
    public static class FinancialReports {

        private final ReportingServices.Statements reports;

        public FinancialReports(ReportingServices.Statements reports) { this.reports = reports; }

        @GetMapping("/reports/trial-balance")
        @RequirePermission("fin.reports.view")
        public TrialBalanceDto trialBalance(@RequestParam(required = false) LocalDate from, @RequestParam(required = false) LocalDate to) { return reports.trialBalance(from, to); }

        @GetMapping("/reports/profit-and-loss")
        @RequirePermission("fin.reports.view")
        public ProfitAndLossDto profitAndLoss(@RequestParam LocalDate from, @RequestParam LocalDate to) { return reports.profitAndLoss(from, to); }

        @GetMapping("/reports/balance-sheet")
        @RequirePermission("fin.reports.view")
        public BalanceSheetDto balanceSheet(@RequestParam(required = false) LocalDate asOf) { return reports.balanceSheet(asOf); }

        @GetMapping("/year-end-close/preview")
        @RequirePermission("fin.reports.view")
        public YearEndCloseDto previewYearEnd(@RequestParam LocalDate yearEnd) { return reports.previewYearEnd(yearEnd); }

        @PostMapping("/year-end-close")
        @RequirePermission("fin.periods.close")
        public YearEndCloseDto closeYear(@Valid @RequestBody YearEndCloseRequest request) { return reports.closeYear(request); }
    }
}
