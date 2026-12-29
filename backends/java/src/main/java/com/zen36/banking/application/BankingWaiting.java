package com.zen36.banking.application;

import com.zen36.banking.domain.AccessRequest;
import com.zen36.banking.domain.AccessStatus;
import com.zen36.infrastructure.notifications.WaitingApprovals.Waiting;
import com.zen36.infrastructure.notifications.WaitingSource;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Requests for access to the core banking system. */
@Component
class BankingWaiting implements WaitingSource {

    private final Store store;

    BankingWaiting(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<Waiting> waiting(boolean mine) {
        var caller = CurrentUser.get();
        if (!mine && !caller.has("bnk.access.approve")) {
            return List.of();
        }
        return store.list(AccessRequest.class, "select r from AccessRequest r where r.status = ?1", AccessStatus.PendingApproval).stream()
            .filter(r -> r.getRequestedBy().equalsIgnoreCase(caller.userName()) == mine)
            .map(r -> new Waiting("bnk.access_request", r.getNumber(), r.getName(), null, null, "/banking/approvals/" + r.getNumber(), r.getRequestedBy(), r.changedAt())).toList();
    }
}
