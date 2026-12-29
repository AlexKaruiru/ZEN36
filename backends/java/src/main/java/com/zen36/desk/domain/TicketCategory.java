package com.zen36.desk.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** What a ticket is about, and who hears when one is late or belongs to nobody. */
@Entity
@Table(name = "categories", schema = "desk")
public class TicketCategory extends AuditableEntity {

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "escalate_to", nullable = false, length = 100)
    private String escalateTo;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected TicketCategory() { }

    public TicketCategory(String name, String escalateTo) { change(name, escalateTo, true); }

    public void change(String newName, String person, boolean inUse) {
        if (DeskErrors.unfitText(newName, 100) || DeskErrors.unfitText(person, 100)) {
            throw DeskErrors.invalid("A category needs a name of up to 100 characters and a person to escalate to.").toException();
        }
        name = newName.strip();
        escalateTo = DeskErrors.user(person);
        isActive = inUse;
    }

    public String getName() { return name; }

    public String getEscalateTo() { return escalateTo; }

    public boolean isActive() { return isActive; }
}
