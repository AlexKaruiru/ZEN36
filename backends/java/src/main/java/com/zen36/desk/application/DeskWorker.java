package com.zen36.desk.application;

import com.zen36.infrastructure.security.CurrentUser;
import java.util.concurrent.TimeUnit;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** Looks at the deadlines every 30 seconds. */
@Component
@ConditionalOnProperty(name = "zen36.workers.enabled", matchIfMissing = true)
class DeskWorker {

    private static final Logger LOG = LoggerFactory.getLogger(DeskWorker.class);

    private final DeskDeadlines deadlines;

    DeskWorker(DeskDeadlines deadlines) { this.deadlines = deadlines; }

    @Scheduled(initialDelay = 30, fixedDelay = 30, timeUnit = TimeUnit.SECONDS)
    void checkDeadlines() {
        try {
            CurrentUser.runAs(DeskDeadlines.ACTOR, () -> {
                deadlines.run();
                return null;
            });
        } catch (RuntimeException e) {
            LOG.error("The deadlines of staff tickets could not be checked. {}", e.getMessage());
        }
    }
}
