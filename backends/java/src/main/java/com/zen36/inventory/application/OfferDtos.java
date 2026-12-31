package com.zen36.inventory.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.inventory.contracts.Offers.OfferKind;
import com.zen36.inventory.domain.Offer;
import com.zen36.inventory.domain.OfferState;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Weekday;
import jakarta.validation.constraints.NotNull;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Request and response shapes of offers, field for field the same as the .NET DTOs. changedBy = the maker. */
public final class OfferDtos {

    private OfferDtos() { }

    /**
     * value: percent, or money with tax: see the kind. quantity: from this many on; units in a set; units to buy. days: empty or left out for every day.
     * items, groups: what it is for; both empty: everything.
     */
    public record SaveOfferRequest(String name, @NotNull OfferKind kind, @NotNull BigDecimal value, Integer quantity, Integer freeQuantity, @NotNull LocalDate firstDay,
                                   @NotNull LocalDate lastDay, List<@NotNull Weekday> days, LocalTime from, LocalTime to, List<String> items, List<String> groups) { }

    public record OfferDto(UUID id, String code, String name, OfferKind kind, BigDecimal value, Integer quantity, Integer freeQuantity, LocalDate firstDay, LocalDate lastDay,
                           List<Weekday> days, LocalTime from, LocalTime to, List<String> items, List<String> groups, OfferState state, OffsetDateTime stoppedAt, String stoppedBy,
                           ApprovalStatus status, String changedBy, OffsetDateTime changedAt, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks) {
        static OfferDto of(Offer o) {
            return new OfferDto(o.getId(), o.getCode(), o.getName(), o.getKind(), o.getValue(), o.getQuantity(), o.getFreeQuantity(), o.getFirstDay(), o.getLastDay(), o.getDays(),
                o.getFromTime(), o.getToTime(), o.getItems(), o.getGroups(), o.stateOn(BusinessTime.today()), o.getStoppedAt(), o.getStoppedBy(), o.getStatus(),
                o.getMaker() == null ? o.getCreatedBy() : o.getMaker(), o.changedAt(), o.getVerifiedBy(), o.getVerifiedAt(), o.getVerifierRemarks());
        }
    }
}
