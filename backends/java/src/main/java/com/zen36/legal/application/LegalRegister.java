package com.zen36.legal.application;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.legal.domain.*;
import java.util.List;

/** What the services and the reminders read: the newest first, obligations by due date. */
final class LegalRegister {

    private static final int MOST = 1000;

    private LegalRegister() { }

    static List<LegalContract> contracts(Store store) { return store.top(LegalContract.class, MOST, "select c from LegalContract c order by c.number desc"); }

    static List<LegalCase> cases(Store store, boolean openOnly) {
        return store.top(LegalCase.class, MOST, "select c from LegalCase c " + (openOnly ? "where c.closedOn is null " : "") + "order by c.number desc");
    }

    static List<Obligation> obligations(Store store) { return store.top(Obligation.class, MOST, "select o from Obligation o order by o.nextDueDate nulls last, o.number"); }
}
