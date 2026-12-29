package com.zen36.identity.application;

import com.zen36.infrastructure.security.CurrentUser;
import java.util.concurrent.TimeUnit;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.scheduling.annotation.EnableScheduling;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** The background work of the core. zen36.workers.enabled=false: none (tests and the commands that exit when done). */
@Component
@EnableScheduling
@ConditionalOnProperty(name = "zen36.workers.enabled", matchIfMissing = true)
class Workers implements ApplicationRunner {

    private static final Logger LOG = LoggerFactory.getLogger(Workers.class);

    private final SettingsService settings;
    private final MailService mail;
    private final NotificationDispatcher notifications;

    Workers(SettingsService settings, MailService mail, NotificationDispatcher notifications) {
        this.settings = settings;
        this.mail = mail;
        this.notifications = notifications;
    }

    @Override
    public void run(ApplicationArguments args) { settings.tryLoad(); }

    /** For changes made through another copy of the server. */
    @Scheduled(initialDelay = 1, fixedDelay = 1, timeUnit = TimeUnit.MINUTES)
    void loadSettings() { settings.tryLoad(); }

    @Scheduled(initialDelay = 5, fixedDelay = 5, timeUnit = TimeUnit.SECONDS)
    void sendMail() {
        attempt("system:mail", "The waiting mail could not be read or saved.", () -> {
            for (var id = mail.claim(); id != null; id = mail.claim()) {
                mail.sendClaimed(id);
            }
        });
    }

    @Scheduled(initialDelay = 10, fixedDelay = 10, timeUnit = TimeUnit.SECONDS)
    void notifyPeople() {
        attempt("system:notifications", "Notifications could not be made.", notifications::tellChanges);
        attempt("system:notifications", "Notification mails could not be made.", notifications::mail);
    }

    @Scheduled(initialDelay = 15, fixedDelay = 3600, timeUnit = TimeUnit.SECONDS)
    void remind() { attempt("system:notifications", "Reminders could not be made.", notifications::tellReminders); }

    private static void attempt(String actor, String failed, Runnable step) {
        try {
            CurrentUser.runAs(actor, () -> {
                step.run();
                return null;
            });
        } catch (RuntimeException e) {
            LOG.error("{} {}", failed, e.getMessage());
        }
    }
}
