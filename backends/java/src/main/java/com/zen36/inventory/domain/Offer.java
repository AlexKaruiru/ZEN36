package com.zen36.inventory.domain;

import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.inventory.contracts.Offers.OfferKind;
import com.zen36.inventory.contracts.Offers.OfferOfDay;
import com.zen36.inventory.contracts.Offers.OfferRule;
import com.zen36.sharedkernel.Weekday;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Arrays;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Objects;
import java.util.Set;
import java.util.function.Function;
import org.hibernate.annotations.SQLRestriction;

/**
 * An offer to customers for a time: a percentage or an amount off, three for the price of two. Someone else approves it before it runs; a correction
 * waits for approval again, and the offer does not run until then. A receipt keeps the offers it was sold with.
 */
@Entity
@Table(name = "offers", schema = "inv")
@SQLRestriction("is_deleted = false")
public class Offer extends ApprovableEntity {

    public static final String RECORD_TYPE = "inv.offer";
    private static final int MAX_SCOPES = 500;
    private static final int EVERY_DAY = 127;
    private static final BigDecimal HUNDRED = BigDecimal.valueOf(100);

    /** What an offer is, as entered. days: empty for every day. */
    public record Terms(String name, OfferKind kind, BigDecimal value, Integer quantity, Integer freeQuantity, LocalDate firstDay, LocalDate lastDay, List<Weekday> days,
                        LocalTime from, LocalTime to, List<String> items, List<String> groups) { }

    /** Given by the system: OFF-000001. */
    @Column(name = "code", nullable = false, length = 20)
    private String code;

    /** What the customer reads on the receipt. */
    @Column(name = "name", nullable = false, length = 60)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private OfferKind kind;

    @Column(name = "value", nullable = false, precision = 19, scale = 4)
    private BigDecimal value;

    @Column(name = "quantity")
    private Integer quantity;

    @Column(name = "free_quantity")
    private Integer freeQuantity;

    @Column(name = "first_day", nullable = false)
    private LocalDate firstDay;

    @Column(name = "last_day", nullable = false)
    private LocalDate lastDay;

    /** Bit 0 = Sunday to bit 6 = Saturday; 127: every day. */
    @Column(name = "days_mask", nullable = false)
    private int daysMask = EVERY_DAY;

    @Column(name = "from_time")
    private LocalTime fromTime;

    @Column(name = "to_time")
    private LocalTime toTime;

    /** Stopped before its last day; it does not come back. */
    @Column(name = "stopped_at")
    private OffsetDateTime stoppedAt;

    @Column(name = "stopped_by", length = 100)
    private String stoppedBy;

    /** None: everything the shop sells. */
    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private Set<OfferScope> scopes = new LinkedHashSet<>();

    protected Offer() { }

    public static Offer create(String code, Terms terms) {
        var offer = new Offer();
        offer.code = code;
        offer.set(terms);
        return offer;
    }

    public void correct(Terms terms) {
        if (stoppedAt != null) {
            throw InvErrors.offerStopped(code).toException();
        }
        set(terms);
        markEdited();
    }

    private void set(Terms t) {
        if (unfit(t.name(), 60)) {
            throw InvErrors.OFFER_NAME_INVALID.toException();
        }
        var isMoney = t.kind() == OfferKind.AmountOff || t.kind() == OfferKind.SetPrice;
        if (t.value().signum() <= 0 || !fits(t.value(), 2) || !isMoney && t.value().compareTo(HUNDRED) > 0 || !countsFit(t)) {
            throw InvErrors.OFFER_VALUE_INVALID.toException();
        }
        if (t.lastDay().isBefore(t.firstDay()) || t.from() != null && t.to() != null && !t.to().isAfter(t.from())) {
            throw InvErrors.OFFER_TIME_INVALID.toException();
        }
        if (t.items().size() + t.groups().size() > MAX_SCOPES) {
            throw InvErrors.OFFER_TOO_WIDE.toException();
        }
        name = t.name().trim();
        kind = t.kind();
        value = t.value();
        quantity = t.quantity();
        freeQuantity = t.freeQuantity();
        firstDay = t.firstDay();
        lastDay = t.lastDay();
        fromTime = t.from();
        toTime = t.to();
        daysMask = t.days().isEmpty() ? EVERY_DAY : t.days().stream().mapToInt(d -> 1 << d.ordinal()).reduce(0, (a, b) -> a | b);
        // Those that stay are the same rows.
        scopes.removeIf(s -> s.getItemCode() != null ? !t.items().contains(s.getItemCode()) : !t.groups().contains(s.getGroupCode()));
        var items = getItems();
        var groups = getGroups();
        t.items().stream().filter(i -> !items.contains(i)).forEach(i -> scopes.add(new OfferScope(this, i, null)));
        t.groups().stream().filter(g -> !groups.contains(g)).forEach(g -> scopes.add(new OfferScope(this, null, g)));
    }

    private static boolean countsFit(Terms t) {
        return switch (t.kind()) {
            case SetPrice -> isCount(t.quantity(), 2) && t.freeQuantity() == null;
            case BuyGet -> isCount(t.quantity(), 1) && isCount(t.freeQuantity(), 1);
            default -> (t.quantity() == null || isCount(t.quantity(), 1)) && t.freeQuantity() == null;
        };
    }

    private static boolean isCount(Integer count, int least) { return count != null && count >= least && count <= 1000; }

    /** At once, and without approval: a wrong price on the shelf must not wait. */
    public void stop(String user) {
        if (!isApproved() || stoppedAt != null) {
            throw InvErrors.offerNotRunning(code).toException();
        }
        stoppedAt = OffsetDateTime.now(ZoneOffset.UTC);
        stoppedBy = user;
    }

    private boolean isOnWeekday(Weekday day) { return (daysMask & 1 << day.ordinal()) != 0; }

    /** Whether it runs at some hour of this day. */
    public boolean runsOn(LocalDate day) {
        return isApproved() && stoppedAt == null && !day.isBefore(firstDay) && !day.isAfter(lastDay) && isOnWeekday(Weekday.of(day));
    }

    public OfferState stateOn(LocalDate today) {
        if (stoppedAt != null) {
            return OfferState.Stopped;
        }
        if (!isApproved()) {
            return getStatus() == ApprovalStatus.Rejected ? OfferState.Rejected : OfferState.Waiting;
        }
        return today.isBefore(firstDay) ? OfferState.Coming : today.isAfter(lastDay) ? OfferState.Ended : OfferState.Running;
    }

    public OfferOfDay toRule() { return new OfferOfDay(new OfferRule(code, name, kind, value, quantity, freeQuantity, getItems(), getGroups()), fromTime, toTime); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public OfferKind getKind() { return kind; }

    public BigDecimal getValue() { return value; }

    public Integer getQuantity() { return quantity; }

    public Integer getFreeQuantity() { return freeQuantity; }

    public LocalDate getFirstDay() { return firstDay; }

    public LocalDate getLastDay() { return lastDay; }

    public List<Weekday> getDays() { return Arrays.stream(Weekday.values()).filter(this::isOnWeekday).toList(); }

    public LocalTime getFromTime() { return fromTime; }

    public LocalTime getToTime() { return toTime; }

    public OffsetDateTime getStoppedAt() { return stoppedAt; }

    public String getStoppedBy() { return stoppedBy; }

    public List<String> getItems() { return codes(OfferScope::getItemCode); }

    public List<String> getGroups() { return codes(OfferScope::getGroupCode); }

    private List<String> codes(Function<OfferScope, String> of) { return scopes.stream().map(of).filter(Objects::nonNull).sorted().toList(); }
}
