package com.zen36.banking.application;

import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.date;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.money;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.number;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.banking.domain.*;
import com.zen36.hr.contracts.StaffDirectory;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportParameter;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.temporal.ChronoUnit;
import java.util.Comparator;
import java.util.List;
import java.util.TreeMap;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** For auditors: who had core banking access on a date, leavers still active, access requests and GL batches. */
@Component
@Transactional(readOnly = true)
class BankingReports implements ReportSource {

    private static final String PERMISSION = "bnk.reports.view";
    private static final List<ReportParameter> BETWEEN = List.of(needed("from", "From", ParameterType.Date), needed("to", "To", ParameterType.Date));
    private static final List<ReportDefinition> REPORTS = List.of(
        new ReportDefinition("bnk.access_register", "Core banking access on a date", "bnk", PERMISSION,
            "Staff with an active core banking user at the end of the day, with branch and roles (from completed requests).", List.of(needed("date", "As at", ParameterType.Date)),
            List.of(text("staff", "Staff"), text("name", "Name"), text("user", "Core user"), text("branch", "Branch"), text("roles", "Roles"), date("since", "Since"), text("request", "Last request"))),
        new ReportDefinition("bnk.leavers", "Leavers with access", "bnk", PERMISSION, "Staff who left in HR but whose core banking user is still active.", List.of(),
            List.of(text("staff", "Staff"), text("name", "Name"), date("exit", "Left"), number("days", "Days since"), text("user", "Core user"), text("request", "Open request"),
                text("status", "Request status"))),
        new ReportDefinition("bnk.requests", "Access requests", "bnk", PERMISSION, "Requests raised between two days, with maker, checker and outcome.", BETWEEN,
            List.of(text("number", "Request"), text("kind", "Kind"), text("reason", "Reason"), text("staff", "Staff"), text("name", "Name"), text("branch", "Branch"), text("roles", "Roles"),
                text("status", "Status"), text("requestedBy", "Raised by"), text("approvedBy", "Approved by"), date("completed", "Completed"), text("error", "Error"))),
        new ReportDefinition("bnk.gl_batches", "Core banking GL batches", "bnk", PERMISSION, "Daily GL totals imported between two days, and their ledger journals.", BETWEEN,
            List.of(date("date", "Business date"), number("lines", "Lines"), money("debit", "Debit"), money("credit", "Credit"), text("status", "Status"), text("journal", "Journal"))));

    private final Store store;
    private final StaffDirectory staff;

    BankingReports(Store store, StaffDirectory staff) {
        this.store = store;
        this.staff = staff;
    }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        return switch (code) {
            case "bnk.access_register" -> accessRegister(args.date("date"));
            case "bnk.leavers" -> leavers(LocalDate.now(ZoneOffset.UTC));
            case "bnk.requests" -> requests(args.date("from"), args.date("to"));
            default -> batches(args.date("from"), args.date("to"));
        };
    }

    private static OffsetDateTime startOf(LocalDate day) { return day.atStartOfDay().atOffset(ZoneOffset.UTC); }

    /** Null for none. */
    private static LocalDate day(OffsetDateTime at) { return at == null ? null : at.withOffsetSameInstant(ZoneOffset.UTC).toLocalDate(); }

    /** The last completed request of each person decides. */
    private ReportDataset accessRegister(LocalDate date) {
        var last = new TreeMap<String, AccessRequest>();
        store.list(AccessRequest.class, "select r from AccessRequest r where r.status = ?1 and r.completedAt < ?2 order by r.completedAt, r.number", AccessStatus.Done, startOf(date.plusDays(1)))
            .forEach(r -> last.put(r.getStaffCode(), r));
        var found = ReportDataset.of(last.values().stream().filter(r -> r.getKind() != AccessKind.Disable)
            .map(r -> row(r.getStaffCode(), r.getName(), r.getCoreUserId(), r.getCoreBranchCode(), r.getRoles(), day(r.getCompletedAt()), r.getNumber())));
        return found.withNotes(found.rows().size() + " active users at the end of " + date + ".");
    }

    private ReportDataset leavers(LocalDate today) {
        var users = store.list(CoreUser.class, "select u from CoreUser u where u.status = ?1", CoreUserStatus.Active).stream().collect(Collectors.toMap(CoreUser::getStaffCode, u -> u));
        var open = store.list(AccessRequest.class, "select r from AccessRequest r where r.status in ?1", List.of(AccessStatus.PendingApproval, AccessStatus.Approved, AccessStatus.Failed)).stream()
            .collect(Collectors.toMap(AccessRequest::getStaffCode, r -> r));
        return ReportDataset.of(staff.staff().stream().filter(p -> p.exitDate() != null && p.exitDate().isBefore(today) && users.containsKey(code(p.code())))
            .sorted(Comparator.comparing(StaffDirectory.StaffInfo::exitDate)).map(p -> {
                var staffCode = code(p.code());
                var request = open.get(staffCode);
                return row(staffCode, p.name(), p.exitDate(), ChronoUnit.DAYS.between(p.exitDate(), today), users.get(staffCode).getCoreUserId(), request == null ? null : request.getNumber(),
                    request == null ? null : request.getStatus().name());
            }));
    }

    private ReportDataset requests(LocalDate from, LocalDate to) {
        return ReportDataset.of(store.list(AccessRequest.class, "select r from AccessRequest r where r.createdAt >= ?1 and r.createdAt < ?2 order by r.number", startOf(from), startOf(to.plusDays(1)))
            .stream().map(r -> row(r.getNumber(), r.getKind().name(), r.getReason().name(), r.getStaffCode(), r.getName(), r.getCoreBranchCode(), r.getRoles(), r.getStatus().name(), r.getRequestedBy(),
                r.getApprovedBy(), day(r.getCompletedAt()), r.getLastError())));
    }

    private ReportDataset batches(LocalDate from, LocalDate to) {
        var found = ReportDataset.of(store.list(CoreGlBatch.class, "select b from CoreGlBatch b where b.businessDate between ?1 and ?2 order by b.businessDate", from, to).stream()
            .map(b -> row(b.getBusinessDate(), b.getLines().size(), b.debit(), b.credit(), b.getStatus().name(), b.getJournalNumber())));
        return found.withTotals(null, found.rows().stream().mapToInt(r -> (Integer) r.get(1)).sum(), found.sum(2), found.sum(3), null, null);
    }
}
