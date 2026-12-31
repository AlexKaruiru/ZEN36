package com.zen36.inventory.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.inventory.application.OfferDtos.OfferDto;
import com.zen36.inventory.application.OfferDtos.SaveOfferRequest;
import com.zen36.inventory.contracts.Offers;
import com.zen36.inventory.domain.InvErrors;
import com.zen36.inventory.domain.Offer;
import com.zen36.sharedkernel.Error;
import java.time.LocalDate;
import java.util.HashSet;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Offers to customers, and which of them run on a day. */
// Not yet: offers for some shops or customers only, buy one item and get another, a limit per customer, vouchers, what an offer has cost.
@Service
@Transactional
public class OfferService implements Offers {

    private final Store store;
    private final DocumentNumbers numbers;
    private final ApprovalPolicy approvals;

    OfferService(Store store, DocumentNumbers numbers, ApprovalPolicy approvals) {
        this.store = store;
        this.numbers = numbers;
        this.approvals = approvals;
    }

    @Transactional(readOnly = true)
    public List<OfferDto> list() { return store.list(Offer.class, "select o from Offer o order by o.code desc").stream().map(OfferDto::of).toList(); }

    @Transactional(readOnly = true)
    public OfferDto get(UUID id) { return OfferDto.of(found(store.find(Offer.class, id), id)); }

    @Override
    @Transactional(readOnly = true)
    public List<OfferOfDay> on(LocalDate day) {
        return store.list(Offer.class, "select o from Offer o where o.status = ?1 and o.stoppedAt is null and o.firstDay <= ?2 and o.lastDay >= ?2", ApprovalStatus.Approved, day).stream()
            .filter(o -> o.runsOn(day)).map(Offer::toRule).toList();
    }

    public OfferDto create(SaveOfferRequest r) {
        var terms = terms(r);
        var offer = Offer.create(numbers.next("inv", "OFF", "OFF"), terms);
        approvals.apply(offer, Offer.RECORD_TYPE);
        store.add(offer);
        store.flush();
        return OfferDto.of(offer);
    }

    /** It waits for approval again, and does not run until then. */
    public OfferDto correct(UUID id, SaveOfferRequest r) {
        var terms = terms(r);
        return change(id, offer -> {
            offer.correct(terms);
            approvals.apply(offer, Offer.RECORD_TYPE);
        });
    }

    public OfferDto approve(UUID id, ApprovalDecisionRequest decision) { return change(id, offer -> ApprovalDecisionRequest.approve(offer, decision)); }

    public OfferDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, offer -> ApprovalDecisionRequest.reject(offer, decision)); }

    public OfferDto stop(UUID id) { return change(id, offer -> offer.stop(CurrentUser.userName())); }

    private OfferDto change(UUID id, Consumer<Offer> work) {
        var offer = found(store.lock(Offer.class, id), id);
        work.accept(offer);
        store.flush();
        return OfferDto.of(offer);
    }

    /** The items and groups it names must exist. */
    private Offer.Terms terms(SaveOfferRequest r) {
        var items = known(r.items(), "select i.code from Item i where i.code in ?1", InvErrors::itemNotFound);
        var groups = known(r.groups(), "select g.code from ItemGroup g where g.code in ?1", InvErrors::groupNotFound);
        return new Offer.Terms(r.name(), r.kind(), r.value(), r.quantity(), r.freeQuantity(), r.firstDay(), r.lastDay(), r.days() == null ? List.of() : r.days(), r.from(), r.to(), items, groups);
    }

    private List<String> known(List<String> given, String jpql, Function<String, Error> missing) {
        if (given == null || given.isEmpty()) {
            return List.of();
        }
        var codes = given.stream().map(c -> code(c)).distinct().toList();
        var found = new HashSet<>(store.list(String.class, jpql, codes));
        codes.stream().filter(c -> !found.contains(c)).findFirst().ifPresent(c -> {
            throw missing.apply(c).toException();
        });
        return codes;
    }

    private static Offer found(Offer offer, UUID id) {
        if (offer == null) {
            throw InvErrors.offerNotFound(id).toException();
        }
        return offer;
    }
}
