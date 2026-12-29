package com.zen36.ledger.application;

import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.money;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.of;

import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportColumn;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import com.zen36.ledger.application.LedgerDtos.*;
import java.util.List;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Financial statements for the catalogue of reports, with the same figures as the ledger's own answers. */
@Component
@Transactional(readOnly = true)
class LedgerReports implements ReportSource {

    private static final String PERMISSION = "fin.reports.view";
    private static final List<ReportColumn> STATEMENT = List.of(text("section", "Section"), text("accountCode", "Account"), text("accountName", "Name"), money("amount", "Amount"));
    private static final List<ReportDefinition> REPORTS = List.of(
        new ReportDefinition("fin.trial_balance", "Trial balance", "fin", PERMISSION, "Balances per account; movements only when From is given.",
            List.of(of("from", "From", ParameterType.Date), of("to", "To", ParameterType.Date)),
            List.of(text("accountCode", "Account"), text("accountName", "Name"), text("accountType", "Type"), money("debit", "Debit"), money("credit", "Credit"))),
        new ReportDefinition("fin.profit_and_loss", "Profit and loss", "fin", PERMISSION, "Income and expenses for the period (year-end closing journals left out).",
            List.of(needed("from", "From", ParameterType.Date), needed("to", "To", ParameterType.Date)), STATEMENT),
        new ReportDefinition("fin.balance_sheet", "Balance sheet", "fin", PERMISSION, "Assets, liabilities and equity; unclosed profit shown as current earnings.",
            List.of(of("asOf", "As of", ParameterType.Date)), STATEMENT));

    private final ReportingServices.Statements statements;

    LedgerReports(ReportingServices.Statements statements) { this.statements = statements; }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        return switch (code) {
            case "fin.trial_balance" -> trialBalance(statements.trialBalance(args.date("from"), args.date("to")));
            case "fin.profit_and_loss" -> profitAndLoss(statements.profitAndLoss(args.date("from"), args.date("to")));
            default -> balanceSheet(statements.balanceSheet(args.date("asOf")));
        };
    }

    private static ReportDataset trialBalance(TrialBalanceDto t) {
        return ReportDataset.of(t.rows().stream().map(r -> row(r.accountCode(), r.accountName(), r.accountType().name(), r.debit(), r.credit())))
            .withTotals(null, "Total", null, t.totalDebit(), t.totalCredit()).withNotes("To " + t.to() + (t.from() == null ? "" : ", from " + t.from()));
    }

    private static ReportDataset profitAndLoss(ProfitAndLossDto p) {
        return ReportDataset.of(Stream.concat(section("Income", p.income()), section("Expenses", p.expenses()))).withTotals(null, null, "Net profit", p.netProfit())
            .withNotes("Total income " + ReportDataset.money(p.totalIncome()), "Total expenses " + ReportDataset.money(p.totalExpenses()));
    }

    private static ReportDataset balanceSheet(BalanceSheetDto b) {
        return ReportDataset.of(Stream.of(section("Assets", b.assets()), section("Liabilities", b.liabilities()), section("Equity", b.equity()),
                Stream.of(row("Equity", null, "Current earnings", b.currentEarnings()))).flatMap(s -> s))
            .withTotals(null, null, "Assets - liabilities - equity", b.difference())
            .withNotes("As of " + b.asOf(), "Total assets " + ReportDataset.money(b.totalAssets()), "Total liabilities " + ReportDataset.money(b.totalLiabilities()),
                "Total equity " + ReportDataset.money(b.totalEquity()));
    }

    private static Stream<List<Object>> section(String name, List<StatementRowDto> rows) { return rows.stream().map(r -> row(name, r.accountCode(), r.accountName(), r.amount())); }
}
