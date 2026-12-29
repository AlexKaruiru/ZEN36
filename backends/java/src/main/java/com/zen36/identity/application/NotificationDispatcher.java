package com.zen36.identity.application;

import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.MailMessage;
import com.zen36.identity.domain.Notification;
import com.zen36.identity.domain.Notification.Category;
import com.zen36.identity.domain.Notification.Delivery;
import com.zen36.identity.domain.NotificationPreference;
import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.notifications.ApprovalChanges;
import com.zen36.infrastructure.notifications.ApprovalChanges.Change;
import com.zen36.infrastructure.notifications.Notices;
import com.zen36.infrastructure.notifications.Notices.Notice;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.notifications.Reminders.Reminder;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.BusinessTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Collection;
import java.util.EnumMap;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.stream.Collectors;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Tells people what waits for them, what became of what they entered and which dates are near, and mails it to those who chose so. Every step
 * may run again, or in two copies of the server at once (also one in .NET): a key is told once per person.
 */
@Service
@Transactional
public class NotificationDispatcher {

    private static final Logger LOG = LoggerFactory.getLogger(NotificationDispatcher.class);
    private static final int MAX_LINES_IN_MAIL = 40;
    /** Microseconds from the year 1, as .NET counts: both backends then give the same news the same key. */
    private static final long YEAR_ONE = 62_135_596_800_000_000L;

    private record Person(String userName, Set<String> permissions, Map<Category, Delivery> wants) {
        Delivery wish(Category category) { return wants.getOrDefault(category, Delivery.App); }
        boolean is(String name) { return userName.equalsIgnoreCase(name); }
    }

    private final Store store;
    private final JdbcClient jdbc;
    private final AuthService auth;
    private final ApprovalChanges changes;
    private final List<Notices> happenings;
    private final List<Reminders> reminders;
    private final Live<MailOptions> mail;
    private final Live<NotificationOptions> options;

    NotificationDispatcher(Store store, JdbcClient jdbc, AuthService auth, ApprovalChanges changes, List<Notices> happenings, List<Reminders> reminders,
                           Live<MailOptions> mail, Live<NotificationOptions> options) {
        this.store = store;
        this.jdbc = jdbc;
        this.auth = auth;
        this.changes = changes;
        this.happenings = happenings;
        this.reminders = reminders;
        this.mail = mail;
        this.options = options;
    }

    public void tellChanges() {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var readUpTo = jdbc.sql("SELECT read_up_to FROM iam.notification_cursor WHERE id = 1 FOR UPDATE").query(OffsetDateTime.class).optional();
        if (readUpTo.isEmpty()) {
            // The first time: from now on, not everything that ever happened.
            jdbc.sql("INSERT INTO iam.notification_cursor (id, read_up_to) VALUES (1, ?) ON CONFLICT DO NOTHING").param(now).update();
            return;
        }
        // Five minutes again each time: a change is seen when its transaction ends, which can be a while after its time stamp.
        var since = readUpTo.get().minusMinutes(5);
        var changed = changes.since(since);
        var happened = happened(since);
        jdbc.sql("UPDATE iam.notification_cursor SET read_up_to = ? WHERE id = 1").param(now).update();
        if (changed.isEmpty() && happened.isEmpty()) {
            return;
        }
        var stillWaiting = changed.stream().filter(Change::isWaiting).collect(Collectors.toMap(Change::key, NotificationDispatcher::waitingKey, (a, b) -> a));
        (changed.isEmpty() ? List.<Notification>of() : store.list(Notification.class, "select n from Notification n where n.recordKey in ?1 and n.kind = ?2 and n.closedAt is null", changed.stream().map(Change::key).toList(), Notification.WAITING))
            .stream().filter(open -> !open.getKey().equals(stillWaiting.get(open.getRecordKey()))).forEach(open -> open.close(now));
        var people = people();
        var news = new ArrayList<Notification>();
        for (var n : happened) {
            people.stream().filter(p -> p.is(n.user()) && p.permissions().contains(n.permission())).forEach(p -> news.add(new Notification(p.userName(), n.key(), Category.Tickets, n.kind(), null,
                n.number(), n.path(), p.wish(Category.Tickets) == Delivery.AppAndMail, now).from(null, n.actor(), n.remarks()).about(n.name())));
        }
        for (var change : changed) {
            if (change.record() != null) {
                about(change, people, now, news);
            }
        }
        addNew(news, people);
    }

    private List<Notice> happened(OffsetDateTime since) {
        var found = new ArrayList<Notice>();
        for (var source : happenings) {
            try {
                found.addAll(source.since(since));
            } catch (RuntimeException e) {
                LOG.error("What {} has to tell could not be read. {}", source.getClass().getSimpleName(), e.getMessage()); // read again next time: the five minutes
            }
        }
        return found;
    }

    private static String waitingKey(Change<?> c) { return c.key() + ":waiting:" + ticks(c.record().changedAt()); } // a correction is news

    private static long ticks(OffsetDateTime at) { return ChronoUnit.MICROS.between(java.time.Instant.EPOCH, at.toInstant()) + YEAR_ONE; }

    private static void about(Change<? extends ApprovableEntity> c, List<Person> people, OffsetDateTime now, List<Notification> news) {
        var record = c.record();
        var maker = record.getMaker() != null ? record.getMaker() : record.getCreatedBy();
        if (c.isWaiting()) {
            // Those who may approve it: neither the maker nor whoever changed it last.
            people.stream().filter(p -> p.permissions().contains(c.notice().permission()) && !p.is(maker) && !p.is(record.lastChangedBy()))
                .forEach(p -> news.add(notice(c, p, waitingKey(c), Category.Approvals, Notification.WAITING, now).from(c.key(), maker, null)));
            return;
        }
        // Approved by the maker: the kind needs no approval.
        if (record.getStatus() == ApprovalStatus.Pending || record.getVerifiedAt() == null || record.getVerifiedBy() == null || record.getVerifiedBy().equalsIgnoreCase(maker)) {
            return;
        }
        var kind = record.getStatus().name().toLowerCase();
        people.stream().filter(p -> p.is(maker)).forEach(p -> news.add(notice(c, p, c.key() + ":" + kind + ":" + ticks(record.getVerifiedAt()), Category.Decisions, kind, now)
            .from(c.key(), record.getVerifiedBy(), record.getVerifierRemarks())));
    }

    private static Notification notice(Change<?> c, Person p, String key, Category category, String kind, OffsetDateTime now) {
        return new Notification(p.userName(), key, category, kind, c.recordType(), c.number(), c.path(), p.wish(category) == Delivery.AppAndMail, now);
    }

    public void tellReminders() {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var today = BusinessTime.today();
        var due = new ArrayList<Reminder>();
        for (var source : reminders) {
            try {
                due.addAll(source.due(today));
            } catch (RuntimeException e) {
                LOG.error("What {} has to tell could not be read. {}", source.getClass().getSimpleName(), e.getMessage()); // the others still count
            }
        }
        if (!due.isEmpty()) {
            var people = people();
            var news = new ArrayList<Notification>();
            for (var r : due) {
                var stage = r.due().isAfter(today) ? "near" : r.due().equals(today) ? "today" : "late";
                people.stream().filter(p -> p.permissions().contains(r.permission()) && (r.user() == null || p.is(r.user())))
                    .forEach(p -> news.add(new Notification(p.userName(), r.kind() + ":" + r.id() + ":" + r.due().toString().replace("-", "") + ":" + stage, Category.Reminders, r.kind(), null,
                        r.number(), r.path(), p.wish(Category.Reminders) == Delivery.AppAndMail, now).due(r.name(), r.due())));
            }
            addNew(news, people);
        }
        jdbc.sql("DELETE FROM iam.notifications WHERE created_at < ?").param(now.minusDays(Math.max(options.get().keepDays(), 1))).update();
    }

    /** One mail per person with all that is new, at most every so many minutes. */
    public void mail() {
        if (!mail.get().isReady()) {
            return;
        }
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var waiting = store.list(Notification.class, "select n from Notification n where n.byMail = true and n.mailedAt is null and n.readAt is null and n.closedAt is null"
            + " and not exists (select 1 from Notification m where m.userName = n.userName and m.mailedAt > ?1) order by n.createdAt", now.minusMinutes(options.get().mailEveryMinutes()));
        waiting.stream().collect(Collectors.groupingBy(Notification::getUserName)).forEach((name, list) -> {
            list.forEach(n -> n.mailed(now));
            var user = store.first(AppUser.class, "select u from AppUser u where u.userName = ?1", name);
            if (user != null && user.canSignIn() && MailMessage.isAddress(user.getEmail())) {
                store.add(MailMessage.notice(user.getEmail(), subject(list), body(user.getDisplayName(), list), now));
            }
        });
    }

    private void addNew(Collection<Notification> news, List<Person> people) {
        var byName = people.stream().collect(Collectors.toMap(Person::userName, p -> p));
        var wanted = news.stream().filter(n -> byName.get(n.getUserName()).wish(n.getCategory()) != Delivery.Off).toList();
        if (wanted.isEmpty()) {
            return;
        }
        var told = new HashSet<String>();
        store.list(Notification.class, "select n from Notification n where n.key in ?1", wanted.stream().map(Notification::getKey).distinct().toList())
            .forEach(n -> told.add(n.getUserName() + "|" + n.getKey()));
        wanted.stream().filter(n -> told.add(n.getUserName() + "|" + n.getKey())).forEach(store::add);
        store.flush();
    }

    private List<Person> people() {
        var wishes = new HashMap<String, Map<Category, Delivery>>();
        store.list(NotificationPreference.class, "select p from NotificationPreference p")
            .forEach(p -> wishes.computeIfAbsent(p.getUserName(), u -> new EnumMap<>(Category.class)).put(p.getCategory(), p.getDelivery()));
        return store.list(AppUser.class, "select u from AppUser u").stream().filter(AppUser::canSignIn)
            .map(u -> new Person(u.getUserName(), Set.copyOf(auth.permissionsFor(u)), wishes.getOrDefault(u.getUserName(), Map.of()))).toList();
    }

    private static String subject(List<Notification> list) { return list.size() == 1 ? oneLine(NotificationText.of(list.getFirst())) : "ZEN36: " + list.size() + " notifications"; }

    private static String oneLine(String text) {
        var line = text.replaceAll("\\p{Cntrl}", " ");
        return line.length() > MailMessage.MAX_SUBJECT ? line.substring(0, MailMessage.MAX_SUBJECT) : line;
    }

    private String body(String name, List<Notification> list) {
        var site = options.get().appUrl();
        var end = "\n\nYou choose which notifications you get by e-mail under Notifications in ZEN36." + (site.isEmpty() ? "" : "\n" + site + "/notifications");
        var body = new StringBuilder("Hello " + name + ",\n");
        var shown = 0;
        for (var n : list.subList(0, Math.min(list.size(), MAX_LINES_IN_MAIL))) {
            var item = "\n- " + oneLine(NotificationText.of(n)) + (site.isEmpty() ? "" : "\n  " + site + n.getPath());
            if (body.length() + item.length() + end.length() + 50 > MailMessage.MAX_BODY) {
                break;
            }
            body.append(item);
            shown++;
        }
        return body + (shown < list.size() ? "\n- and " + (list.size() - shown) + " more" : "") + end;
    }
}
