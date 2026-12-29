package com.zen36.tax.application;


import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.sharedkernel.Checks;
import com.zen36.tax.domain.ReturnStatus;
import com.zen36.tax.domain.TaxObligation;
import com.zen36.tax.domain.TaxReturn;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Returns not filed yet, from a week before they are due until a month after. */
@Component
class TaxReminders implements Reminders {

    private static final int DAYS_BEFORE = 7;
    private static final int DAYS_AFTER = 31;
    private static final int MONTHS_BACK = 3;

    private final Store store;

    TaxReminders(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        var filed = store.list(TaxReturn.class, "select r from TaxReturn r where r.year >= ?1 and r.status <> ?2", today.minusMonths(MONTHS_BACK).getYear(), ReturnStatus.Draft).stream()
            .map(r -> r.getObligationCode() + ":" + r.period()).collect(Collectors.toSet());
        var due = new ArrayList<Reminder>();
        for (var o : store.list(TaxObligation.class, "select o from TaxObligation o where o.isActive = true order by o.code")) {
            for (var back = 1; back <= MONTHS_BACK; back++) {
                var month = Checks.firstOfMonth(today).minusMonths(back);
                var period = TaxReturn.period(month.getYear(), month.getMonthValue());
                var on = o.dueDate(month.getYear(), month.getMonthValue());
                if (o.covers(month.getYear(), month.getMonthValue()) && !filed.contains(o.getCode() + ":" + period) && !on.isAfter(today.plusDays(DAYS_BEFORE))
                    && !on.isBefore(today.minusDays(DAYS_AFTER))) {
                    due.add(new Reminder("tax.return", o.getCode() + ":" + period, period, o.getName(), on, "/tax/calendar", "tax.returns.file", null));
                }
            }
        }
        return due;
    }
}
