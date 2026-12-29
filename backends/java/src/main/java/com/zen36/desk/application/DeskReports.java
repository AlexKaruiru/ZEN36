package com.zen36.desk.application;

import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.number;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;

import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import java.util.List;
import org.springframework.stereotype.Component;

/** The ranking of staff tickets as a report. */
@Component
class DeskReports implements ReportSource {

    private static final List<ReportDefinition> REPORTS = List.of(new ReportDefinition("desk.performance", "Staff ticket performance", "desk", DeskPerformanceService.PERMISSION,
        "Per person: tickets solved between two days, on time or late, working hours to answer and to solve, and what is open now.",
        List.of(needed("from", "From", ParameterType.Date), needed("to", "To", ParameterType.Date)),
        List.of(number("rank", "Rank"), text("person", "User"), text("name", "Name"), number("solved", "Solved"), number("onTime", "On time"), number("late", "Late"), number("onTimePercent", "On time %"),
            number("answerHours", "Hours to answer"), number("solveHours", "Hours to solve"), number("reopened", "Reopened"), number("openNow", "Open now"), number("lateNow", "Late now"))));

    private final DeskPerformanceService performance;

    DeskReports(DeskPerformanceService performance) { this.performance = performance; }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        return ReportDataset.of(performance.rank(args.date("from"), args.date("to")).stream().map(p -> row(p.rank(), p.person(), p.name(), p.solved(), p.onTime(), p.late(), p.onTimePercent(),
            p.answerHours(), p.solveHours(), p.reopened(), p.openNow(), p.lateNow())));
    }
}
