package com.zen36.legal.application;

import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Told to those who act on it: notice dates of contracts, obligations and the next step of cases. Same rules as the reminders screen. */
@Component
class LegalReminders implements Reminders {

    private final Store store;
    private final Live<LegalOptions> options;

    LegalReminders(Store store, Live<LegalOptions> options) {
        this.store = store;
        this.options = options;
    }

    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        var last = today.plusDays(options.get().reminderDays());
        var due = new ArrayList<Reminder>();
        LegalRegister.contracts(store).stream().filter(c -> c.needsNotice(today) && !c.noticeDate().isAfter(last))
            .forEach(c -> due.add(new Reminder("legal.contract", c.getId().toString(), c.getNumber(), c.getTitle(), c.noticeDate(), "/legal/contracts/" + c.getId(), "legal.contracts.manage", null)));
        LegalRegister.obligations(store).stream().filter(o -> o.getNextDueDate() != null && !o.getNextDueDate().isAfter(last))
            .forEach(o -> due.add(new Reminder("legal.obligation", o.getId().toString(), o.getNumber(), o.getTitle(), o.getNextDueDate(), "/legal/obligations/" + o.getId(), "legal.obligations.manage", null)));
        LegalRegister.cases(store, true).stream().filter(c -> c.nextAction() != null && !c.nextAction().getNextActionOn().isAfter(last))
            .forEach(c -> due.add(new Reminder("legal.case", c.getId().toString(), c.getNumber(), c.getTitle(), c.nextAction().getNextActionOn(), "/legal/cases/" + c.getId(), "legal.cases.manage", null)));
        return due;
    }
}
