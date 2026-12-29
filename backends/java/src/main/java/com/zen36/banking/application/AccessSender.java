package com.zen36.banking.application;

import com.zen36.banking.application.BankingDtos.*;
import com.zen36.banking.domain.*;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.Error.DomainException;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import org.springframework.stereotype.Service;

/** Sends approved requests to core banking. Each is saved by itself: what core banking already did is never forgotten because a later one fails. */
@Service
public class AccessSender {

    private final Store store;
    private final OwnTransaction own;
    private final AccessService access;
    private final CoreBankingGateway gateway;
    private final Live<BankingOptions> options;

    AccessSender(Store store, OwnTransaction own, AccessService access, CoreBankingGateway gateway, Live<BankingOptions> options) {
        this.store = store;
        this.own = own;
        this.access = access;
        this.gateway = gateway;
        this.options = options;
    }

    /** Approved ones, and failed ones under the attempt limit: disables first, then the oldest. */
    public AccessProcessDto process() {
        if (!gateway.isOn()) {
            throw BnkErrors.GATEWAY_OFF.toException();
        }
        var due = own.run(() -> store.list(AccessRequest.class, "select r from AccessRequest r where r.status = ?1 or (r.status = ?2 and r.attempts < ?3) order by r.number", AccessStatus.Approved,
            AccessStatus.Failed, options.get().gateway().maxAttempts()));
        var sent = due.stream().sorted(Comparator.comparing(r -> r.getKind() != AccessKind.Disable)).map(r -> own.run(() -> send(r.getId()))).toList();
        var done = (int) sent.stream().filter(r -> r.status() == AccessStatus.Done).count();
        return new AccessProcessDto(done, sent.size() - done, sent);
    }

    private AccessRequestDto send(UUID id) {
        var request = store.lock(AccessRequest.class, id);
        if (request.getStatus() != AccessStatus.Approved && request.getStatus() != AccessStatus.Failed) {
            return AccessRequestDto.of(request); // someone else sent or rejected it a moment ago
        }
        var user = access.coreUser(request.getStaffCode());
        if (request.getKind() != AccessKind.Create && user == null) {
            request.failedWith("Staff " + request.getStaffCode() + " has no core user to " + request.getKind().name().toLowerCase(Locale.ROOT) + ".");
        } else {
            apply(request, user);
        }
        store.flush();
        return AccessRequestDto.of(request);
    }

    private void apply(AccessRequest request, CoreUser user) {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        try {
            request.succeeded(gateway.apply(request, user == null ? null : user.getCoreUserId()), now);
        } catch (DomainException refused) {
            request.failedWith(refused.error().message());
            return;
        }
        if (user == null) {
            store.add(new CoreUser(request.getStaffCode(), request.getName(), request.getCoreUserId(), request.getCoreBranchCode(), List.of(request.getRoles().split(","))));
        } else {
            user.applied(request, now);
        }
    }
}
