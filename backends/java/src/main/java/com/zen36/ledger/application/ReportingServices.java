package com.zen36.ledger.application;

import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.application.LedgerDtos.*;
import com.zen36.ledger.contracts.BudgetChecks;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.contracts.TaxDocumentSource;
import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.ledger.domain.*;
import com.zen36.ledger.domain.FinancialStatements.AccountBalance;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Budgets, financial statements, year-end close and the tax register: everything that reads posted journals. */
public final class ReportingServices {

    private ReportingServices() { }

    private static final LocalDate START = LocalDate.of(1, 1, 1);

    /** Debit and credit totals per account over a date range; accounts without postings are absent. */
    @Component
    public static class Balances {

        private final JdbcClient jdbc;

        public Balances(JdbcClient jdbc) { this.jdbc = jdbc; }

        List<AccountBalance> between(LocalDate from, LocalDate to, boolean excludeYearEnd) {
            return jdbc.sql("""
                SELECT a.code, a.name, a.type, SUM(l.debit), SUM(l.credit)
                  FROM ledger.journal_lines l
                  JOIN ledger.journal_entries e ON e.id = l.journal_entry_id
                  JOIN ledger.accounts a ON a.id = l.account_id
                 WHERE e.entry_date BETWEEN ? AND ? AND (NOT ? OR e.source_module <> ?)
                 GROUP BY a.code, a.name, a.type
                """)
                .params(from == null ? START : from, to, excludeYearEnd, FinancialStatements.YEAR_END_SOURCE)
                .query((rs, n) -> new AccountBalance(rs.getString(1), rs.getString(2), AccountType.valueOf(rs.getString(3)), rs.getBigDecimal(4), rs.getBigDecimal(5)))
                .list();
        }
    }

    /** BudgetService in .NET. */
    @Service
    @Transactional
    public static class Budgets implements BudgetChecks {

        private final Store store;
        private final Balances balances;
        private final ApprovalPolicy approvals;

        public Budgets(Store store, Balances balances, ApprovalPolicy approvals) {
            this.store = store;
            this.balances = balances;
            this.approvals = approvals;
        }

        public List<BudgetDto> list() { return store.list(Budget.class, "select b from Budget b order by b.startMonth desc, b.code").stream().map(BudgetDto::of).toList(); }

        public BudgetDto get(String code) { return BudgetDto.of(find(code)); }

        public BudgetDto create(CreateBudgetRequest r) {
            var budget = Budget.create(r.code(), r.name(), r.startMonth(), r.months(), specs(r.lines(), r.months()));
            if (store.byCode(Budget.class, budget.getCode()) != null) {
                throw LedgerErrors.budgetCodeTaken(budget.getCode()).toException();
            }
            approvals.apply(budget, Budget.RECORD_TYPE);
            store.add(budget);
            store.flushOr(LedgerErrors.budgetCodeTaken(budget.getCode()));
            return BudgetDto.of(budget);
        }

        public BudgetDto update(String code, UpdateBudgetRequest r) {
            return change(code, b -> {
                b.update(r.name(), specs(r.lines(), b.getMonths()), store::flush);
                approvals.apply(b, Budget.RECORD_TYPE);
            });
        }

        public BudgetDto approve(String code, ApprovalDecisionRequest d) { return change(code, b -> b.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public BudgetDto reject(String code, ApprovalDecisionRequest d) { return change(code, b -> b.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public BudgetDto sendBack(String code, ApprovalDecisionRequest d) { return change(code, b -> b.sendBack(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d))); }

        /** Budget against actual per budgeted account over [from, to] (default: the whole budget). */
        public BudgetVsActualDto vsActual(String code, LocalDate from, LocalDate to) {
            var budget = find(code);
            var start = from == null ? budget.getStartMonth() : from;
            var end = to == null ? budget.endDate() : to;
            if (start.isAfter(end)) {
                throw LedgerErrors.BUDGET_RANGE_INVALID.toException();
            }
            var actuals = actuals(start, end);
            var codes = budget.getLines().stream().map(BudgetLine::getAccountCode).distinct().toList();
            var rows = store.list(Account.class, "select a from Account a where a.code in ?1 order by a.code", codes).stream().map(a -> {
                var planned = budget.amountFor(a.getCode(), start, end);
                var actual = actuals.apply(a.getCode());
                var used = planned.signum() == 0 ? null : actual.multiply(BigDecimal.valueOf(100)).divide(planned, 2, RoundingMode.HALF_UP);
                return new BudgetVsActualRowDto(a.getCode(), a.getName(), a.getType(), planned, actual, planned.subtract(actual), used);
            }).toList();
            return new BudgetVsActualDto(budget.getCode(), budget.getStatus(), start, end, rows);
        }

        @Override
        public Availability available(String budgetCode, String accountCode, LocalDate from, LocalDate to) {
            if (from.isAfter(to)) {
                throw LedgerErrors.BUDGET_RANGE_INVALID.toException();
            }
            var budget = find(budgetCode);
            if (!budget.isApproved()) {
                throw LedgerErrors.budgetNotApproved(budget.getCode()).toException();
            }
            var account = store.byCode(Account.class, accountCode.trim());
            if (account == null) {
                throw LedgerErrors.accountNotFound(accountCode).toException();
            }
            var planned = budget.amountFor(account.getCode(), from, to);
            var actual = actuals(from, to).apply(account.getCode());
            return new Availability(budget.getCode(), account.getCode(), from, to, planned, actual, planned.subtract(actual));
        }

        /** Without the closing journal of a year: it would set every actual to 0. */
        private Function<String, BigDecimal> actuals(LocalDate from, LocalDate to) {
            var byCode = balances.between(from, to, true).stream().collect(Collectors.toMap(AccountBalance::code, AccountBalance::natural));
            return code -> byCode.getOrDefault(code, BigDecimal.ZERO);
        }

        private List<Budget.LineSpec> specs(List<BudgetLineRequest> lines, int months) {
            var base = SetupServices.baseOrNull(store);
            var decimals = base == null ? 2 : base.getDecimalPlaces();
            return lines.stream().map(l -> {
                if ((l.amounts() == null) == (l.total() == null)) {
                    throw LedgerErrors.budgetAmountsInvalid(l.accountCode(), months).toException(); // give one of the two
                }
                if (store.byCode(Account.class, l.accountCode().trim()) == null) {
                    throw LedgerErrors.accountNotFound(l.accountCode().trim()).toException();
                }
                return new Budget.LineSpec(l.accountCode(), l.amounts() != null ? l.amounts() : Budget.spread(l.total(), months, decimals));
            }).toList();
        }

        private Budget find(String code) {
            var budget = store.byCode(Budget.class, Rules.code(code));
            if (budget == null) {
                throw LedgerErrors.budgetNotFound(code).toException();
            }
            return budget;
        }

        private BudgetDto change(String code, Consumer<Budget> change) {
            var budget = store.lock(Budget.class, find(code).getId());
            change.accept(budget);
            store.flush();
            return BudgetDto.of(budget);
        }
    }

    /** FinancialReportService in .NET. */
    @Service
    @Transactional
    public static class Statements {

        private final Store store;
        private final Balances balances;
        private final PostingService posting;
        private final Live<LedgerOptions> options;

        public Statements(Store store, Balances balances, PostingService posting, Live<LedgerOptions> options) {
            this.store = store;
            this.balances = balances;
            this.posting = posting;
            this.options = options;
        }

        /** Balances as of `to` (default today); with `from`, movements in the range. */
        public TrialBalanceDto trialBalance(LocalDate from, LocalDate to) {
            var end = to == null ? today() : to;
            if (from != null && from.isAfter(end)) {
                throw LedgerErrors.REPORT_RANGE_INVALID.toException();
            }
            var rows = balances.between(from, end, false).stream().filter(b -> b.net().signum() != 0).sorted(Comparator.comparing(AccountBalance::code))
                .map(b -> new TrialBalanceRowDto(b.code(), b.name(), b.type(), b.net().max(BigDecimal.ZERO), b.net().negate().max(BigDecimal.ZERO))).toList();
            return new TrialBalanceDto(from, end, rows, Rules.sum(rows, TrialBalanceRowDto::debit), Rules.sum(rows, TrialBalanceRowDto::credit));
        }

        /** Year-end closing journals would zero the year out, so they are left out. */
        public ProfitAndLossDto profitAndLoss(LocalDate from, LocalDate to) {
            if (from.isAfter(to)) {
                throw LedgerErrors.REPORT_RANGE_INVALID.toException();
            }
            var pl = FinancialStatements.profitAndLoss(balances.between(from, to, true));
            return new ProfitAndLossDto(from, to, rows(pl.income()), pl.income().total(), rows(pl.expenses()), pl.expenses().total(), pl.netProfit());
        }

        public BalanceSheetDto balanceSheet(LocalDate asOf) {
            var day = asOf == null ? today() : asOf;
            var bs = FinancialStatements.balanceSheet(balances.between(null, day, false));
            return new BalanceSheetDto(day, rows(bs.assets()), bs.assets().total(), rows(bs.liabilities()), bs.liabilities().total(), rows(bs.equity()), bs.currentEarnings(),
                bs.equity().total().add(bs.currentEarnings()), bs.difference());
        }

        public YearEndCloseDto previewYearEnd(LocalDate yearEnd) { return closing(yearEnd, retainedEarnings()); }

        /** One closing journal dated the year end: income and expense to zero, the net to retained earnings. */
        public YearEndCloseDto closeYear(YearEndCloseRequest request) {
            var retained = retainedEarnings();
            // Two closes for the same date run one after the other on the locked period; the second finds nothing to close.
            var period = store.first(FiscalPeriod.class, "select p from FiscalPeriod p where p.startDate <= ?1 and p.endDate >= ?1", request.yearEnd());
            if (period == null || store.lock(FiscalPeriod.class, period.getId()).getStatus() != FiscalPeriod.Status.Open) {
                throw LedgerErrors.yearEndNoPeriod(request.yearEnd()).toException();
            }
            var built = closing(request.yearEnd(), retained);
            var description = Rules.blank(request.description()) ? "Year-end close " + request.yearEnd() : request.description().trim();
            var journal = posting.post(new PostJournalCommand(request.yearEnd(), "YE-" + request.yearEnd(), description,
                built.lines().stream().map(l -> new PostingLine(l.accountCode(), l.debit(), l.credit(), null)).toList(), FinancialStatements.YEAR_END_SOURCE, null));
            return new YearEndCloseDto(built.yearEnd(), retained, built.netProfit(), built.lines(), journal.journalId(), journal.number());
        }

        private YearEndCloseDto closing(LocalDate yearEnd, String retained) {
            var all = balances.between(null, yearEnd, false);
            return new YearEndCloseDto(yearEnd, retained, FinancialStatements.profitAndLoss(all).netProfit(), FinancialStatements.yearEndClosing(all, retained), null, null);
        }

        private String retainedEarnings() {
            var code = Rules.clean(options.get().retainedEarningsAccountCode());
            var account = code == null ? null : store.byCode(Account.class, code);
            if (account == null || !account.isActive() || account.getType() != AccountType.Equity) {
                throw LedgerErrors.RETAINED_EARNINGS_NOT_SET.toException();
            }
            return account.getCode();
        }

        private static LocalDate today() { return BusinessTime.today(); }

        private static List<StatementRowDto> rows(FinancialStatements.Section section) {
            return section.accounts().stream().map(a -> new StatementRowDto(a.code(), a.name(), a.natural())).toList();
        }
    }

    /** EfTaxRegister in .NET. */
    @Service
    @Transactional(readOnly = true)
    public static class TaxDocuments implements TaxRegister {

        private final Store store;

        private final List<TaxDocumentSource> others;

        public TaxDocuments(Store store, List<TaxDocumentSource> others) {
            this.store = store;
            this.others = others;
        }

        @Override
        public List<TaxDocument> taxDocuments(LocalDate from, LocalDate to) {
            var rates = store.list(TaxCode.class, "select t from TaxCode t").stream().collect(Collectors.toMap(TaxCode::getCode, TaxCode::getRate));
            Function<String, BigDecimal> rate = code -> code == null ? BigDecimal.ZERO : rates.getOrDefault(code, BigDecimal.ZERO);
            var found = new ArrayList<TaxDocument>();
            for (var i : store.list(ArInvoice.class, "select i from ArInvoice i where i.journalId is not null and i.invoiceDate between ?1 and ?2", from, to)) {
                var party = store.find(Customer.class, i.getCustomerId());
                found.add(new TaxDocument(Kind.Sale, i.getNumber(), null, i.getInvoiceDate(), i.getCustomerCode(), party.getName(), party.getTaxNumber(), i.getCurrencyCode(),
                    i.getDescription(), i.getLines().stream().map(l -> new TaxLine(l.getDescription(), l.getTaxCode(), rate.apply(l.getTaxCode()),
                        base(l.getNet(), i.getExchangeRate()), base(l.getTax(), i.getExchangeRate()))).toList(), false));
            }
            for (var b : store.list(ApBill.class, "select b from ApBill b where b.journalId is not null and b.billDate between ?1 and ?2", from, to)) {
                var party = store.find(Supplier.class, b.getSupplierId());
                found.add(new TaxDocument(Kind.Purchase, b.getNumber(), b.getSupplierInvoiceNumber(), b.getBillDate(), b.getSupplierCode(), party.getName(),
                    party.getTaxNumber(), b.getCurrencyCode(), b.getDescription(), b.getLines().stream().map(l -> new TaxLine(l.getDescription(), l.getTaxCode(),
                        rate.apply(l.getTaxCode()), base(l.getNet(), b.getExchangeRate()), base(l.getTax(), b.getExchangeRate()))).toList(), false));
            }
            for (var n : store.list(TradeNote.class, "select n from TradeNote n where n.journalId is not null and n.date between ?1 and ?2", from, to)) {
                var sale = n.getSide() == TradeSide.Receivable;
                var customer = sale ? store.find(Customer.class, n.partyId()) : null;
                var supplier = sale ? null : store.find(Supplier.class, n.partyId());
                found.add(new TaxDocument(sale ? Kind.Sale : Kind.Purchase, n.getNumber(), n.getPartyNumber(), n.date(), n.partyCode(),
                    sale ? customer.getName() : supplier.getName(), sale ? customer.getTaxNumber() : supplier.getTaxNumber(), n.getCurrencyCode(), n.getDescription(),
                    n.getLines().stream().map(l -> new TaxLine(l.getDescription(), l.getTaxCode(), rate.apply(l.getTaxCode()),
                        base(l.getNet(), n.getExchangeRate()).negate(), base(l.getTax(), n.getExchangeRate()).negate())).toList(), true));
            }
            others.stream().flatMap(o -> o.taxDocuments(from, to).stream()).map(d -> new TaxDocument(d.kind(), d.number(), d.partyInvoiceNumber(), d.date(), d.partyCode(),
                d.partyName(), d.partyPin(), d.currencyCode(), d.description(),
                d.lines().stream().map(l -> new TaxLine(l.description(), l.taxCode(), rate.apply(l.taxCode()), l.net(), l.tax())).toList(), d.isNote())).forEach(found::add);
            found.sort(Comparator.comparing(TaxDocument::date).thenComparing(TaxDocument::kind).thenComparing(TaxDocument::number));
            return found;
        }

        private static BigDecimal base(BigDecimal amount, BigDecimal rate) { return amount.multiply(rate).setScale(2, RoundingMode.HALF_UP); }
    }
}
