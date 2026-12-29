package com.zen36.identity.domain;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Id;
import jakarta.persistence.IdClass;
import jakarta.persistence.Table;
import java.io.Serializable;

/** How a person wants to hear of a category. No row: App. */
@Entity
@Table(name = "notification_preferences", schema = "iam")
@IdClass(NotificationPreference.Key.class)
public class NotificationPreference {

    public record Key(String userName, Notification.Category category) implements Serializable { }

    @Id
    @Column(name = "user_name", nullable = false, length = 100)
    private String userName;

    @Id
    @Enumerated(EnumType.STRING)
    @Column(name = "category", nullable = false, length = 20)
    private Notification.Category category;

    @Enumerated(EnumType.STRING)
    @Column(name = "delivery", nullable = false, length = 20)
    private Notification.Delivery delivery;

    protected NotificationPreference() { }

    public NotificationPreference(String userName, Notification.Category category, Notification.Delivery delivery) {
        this.userName = userName;
        this.category = category;
        this.delivery = delivery;
    }

    public void set(Notification.Delivery wanted) { delivery = wanted; }

    public String getUserName() { return userName; }
    public Notification.Category getCategory() { return category; }
    public Notification.Delivery getDelivery() { return delivery; }
}
