package com.zen36.reporting.application;

import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.reporting.application.ReportingDtos.Json;
import com.zen36.reporting.domain.*;
import com.zen36.sharedkernel.Error;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.UUID;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Service;

/** Runs the schedules that are due, each for its owner: with the owner's permissions and branches as they are now. */
@Service
public class DueReports {

    static final String ACTOR = "system:report-scheduler";

    private static final Logger LOG = LoggerFactory.getLogger(DueReports.class);
    private static final int AT_ONCE = 50;

    private final Store store;
    private final OwnTransaction transaction;
    private final ReportCatalogue catalogue;
    private final ReportService reports;
    private final UserDirectory users;

    DueReports(Store store, OwnTransaction transaction, ReportCatalogue catalogue, ReportService reports, UserDirectory users) {
        this.store = store;
        this.transaction = transaction;
        this.catalogue = catalogue;
        this.reports = reports;
        this.users = users;
    }

    /** How many ran. */
    public int run() {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var due = transaction.run(() -> store.top(ReportSchedule.class, AT_ONCE, "select s from ReportSchedule s where s.isActive = true and s.nextRunAt <= ?1 order by s.nextRunAt", now).stream()
            .map(ReportSchedule::getId).toList());
        return (int) due.stream().filter(id -> runOne(id, now)).count();
    }

    /** False when another server took it. */
    private boolean runOne(UUID id, OffsetDateTime now) {
        var taken = transaction.run(() -> {
            var schedule = store.lock(ReportSchedule.class, id);
            return schedule != null && schedule.take(now) ? schedule : null;
        });
        if (taken == null) {
            return false;
        }
        String problem;
        try {
            var rights = users.rightsOf(taken.getOwner());
            CurrentUser.runAs(ACTOR, rights.orgUnits(), () -> transaction.run(() -> {
                var report = catalogue.find(taken.getReportCode(), rights.permissions()::contains);
                return finish(id, reports.keep(report, taken.getFormat(), Json.read(taken.getParametersJson()), id, taken.getOwner()), now);
            }));
            return true;
        } catch (Error.DomainException e) {
            problem = e.getMessage();
        } catch (RuntimeException e) {
            LOG.error("Scheduled report {} ({}) failed", id, taken.getReportCode(), e);
            problem = "The report failed; see the server log.";
        }
        var failed = ReportRun.failed(new ReportRun.Request(taken.getReportCode(), taken.getFormat(), taken.getParametersJson(), id, taken.getOwner(), now), problem);
        transaction.run(() -> {
            store.add(failed);
            return finish(id, failed, now);
        });
        return true;
    }

    private boolean finish(UUID id, ReportRun run, OffsetDateTime now) {
        store.lock(ReportSchedule.class, id).ran(run, now);
        return true;
    }
}
