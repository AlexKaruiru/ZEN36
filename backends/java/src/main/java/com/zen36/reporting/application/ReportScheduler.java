package com.zen36.reporting.application;

import com.zen36.infrastructure.security.CurrentUser;
import java.util.concurrent.TimeUnit;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** Looks for schedules that are due, every minute unless set otherwise. */
@Component
@ConditionalOnProperty(name = {"zen36.workers.enabled", "zen36.reporting.scheduler-enabled"}, matchIfMissing = true)
class ReportScheduler {

    private static final Logger LOG = LoggerFactory.getLogger(ReportScheduler.class);

    private final DueReports due;

    ReportScheduler(DueReports due) { this.due = due; }

    @Scheduled(initialDelay = 30, fixedDelayString = "${zen36.reporting.scheduler-poll-seconds:60}", timeUnit = TimeUnit.SECONDS)
    void runDue() {
        try {
            var ran = CurrentUser.runAs(DueReports.ACTOR, due::run);
            if (ran > 0) {
                LOG.info("Report scheduler ran {} schedule(s)", ran);
            }
        } catch (RuntimeException e) {
            LOG.error("Scheduled reports could not be run. {}", e.getMessage());
        }
    }
}
