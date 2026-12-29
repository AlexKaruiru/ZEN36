package com.zen36.identity.application;

import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.Notification;
import com.zen36.identity.domain.Notification.Category;
import com.zen36.identity.domain.Notification.Delivery;
import com.zen36.identity.domain.NotificationPreference;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.EnumMap;
import java.util.List;
import java.util.UUID;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** The signed-in user's own notifications. */
@Service
@Transactional
public class NotificationService {

    public record NotificationDto(UUID id, Category category, String kind, String recordType, String number, String name, String actor, String remarks, LocalDate due, String path,
                                  OffsetDateTime createdAt, OffsetDateTime readAt, OffsetDateTime closedAt) { }

    public record NotificationCountDto(int unread) { }

    /** ids null: all of them. */
    public record MarkReadRequest(List<UUID> ids) { }

    /** mailTo null: the user has no address, or the server cannot send mail. */
    public record NotificationPreferencesDto(Delivery approvals, Delivery decisions, Delivery reminders, Delivery tickets, String mailTo) { }

    public record NotificationPreferencesRequest(Delivery approvals, Delivery decisions, Delivery reminders, Delivery tickets) { }

    private final Store store;
    private final JdbcClient jdbc;
    private final MailService mail;

    NotificationService(Store store, JdbcClient jdbc, MailService mail) {
        this.store = store;
        this.jdbc = jdbc;
        this.mail = mail;
    }

    private static String user() { return CurrentUser.userName().toLowerCase(); }

    public List<NotificationDto> list(boolean unread, Integer take) {
        return store.top(Notification.class, Math.clamp(take == null ? 200 : take, 1, 500), "select n from Notification n where n.userName = ?1"
            + (unread ? " and n.readAt is null and n.closedAt is null" : "") + " order by n.createdAt desc, n.id desc", user()).stream()
            .map(n -> new NotificationDto(n.getId(), n.getCategory(), n.getKind(), n.getRecordType(), n.getNumber(), n.getName(), n.getActor(), n.getRemarks(), n.getDue(), n.getPath(),
                n.getCreatedAt(), n.getReadAt(), n.getClosedAt())).toList();
    }

    public NotificationCountDto count() {
        return new NotificationCountDto(jdbc.sql("SELECT count(*) FROM iam.notifications WHERE user_name = ? AND read_at IS NULL AND closed_at IS NULL").param(user()).query(Integer.class).single());
    }

    public NotificationCountDto markRead(List<UUID> ids) {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        if (ids == null) {
            jdbc.sql("UPDATE iam.notifications SET read_at = ? WHERE user_name = ? AND read_at IS NULL").params(now, user()).update();
        } else {
            jdbc.sql("UPDATE iam.notifications SET read_at = ? WHERE user_name = ? AND read_at IS NULL AND id = ANY (?)").params(now, user(), ids.toArray(UUID[]::new)).update();
        }
        return count();
    }

    public NotificationPreferencesDto preferences() {
        var mine = new EnumMap<Category, Delivery>(Category.class);
        own().forEach(p -> mine.put(p.getCategory(), p.getDelivery()));
        var person = mail.setup().ready() ? store.first(AppUser.class, "select u from AppUser u where u.userName = ?1", user()) : null;
        var address = person == null || person.getEmail() == null || person.getEmail().isBlank() ? null : person.getEmail();
        return new NotificationPreferencesDto(mine.getOrDefault(Category.Approvals, Delivery.App), mine.getOrDefault(Category.Decisions, Delivery.App),
            mine.getOrDefault(Category.Reminders, Delivery.App), mine.getOrDefault(Category.Tickets, Delivery.App), address);
    }

    public NotificationPreferencesDto setPreferences(NotificationPreferencesRequest r) {
        var wanted = new EnumMap<Category, Delivery>(Category.class);
        wanted.put(Category.Approvals, r.approvals());
        wanted.put(Category.Decisions, r.decisions());
        wanted.put(Category.Reminders, r.reminders());
        wanted.put(Category.Tickets, r.tickets());
        if (wanted.containsValue(null)) {
            throw IdentityErrors.NOTIFICATION_DELIVERY.toException();
        }
        var mine = own();
        wanted.forEach((category, delivery) -> mine.stream().filter(p -> p.getCategory() == category).findFirst()
            .ifPresentOrElse(p -> p.set(delivery), () -> store.add(new NotificationPreference(user(), category, delivery))));
        store.flush();
        return preferences();
    }

    private List<NotificationPreference> own() { return store.list(NotificationPreference.class, "select p from NotificationPreference p where p.userName = ?1", user()); }
}
