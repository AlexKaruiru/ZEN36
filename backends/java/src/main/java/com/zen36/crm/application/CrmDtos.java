package com.zen36.crm.application;

import com.zen36.crm.domain.*;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.Map;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class CrmDtos {

    private CrmDtos() { }

    /** What the forms offer: the people who can sign in (empty with an outside sign-in provider) and the usual currency. */
    public record CrmChoicesDto(List<CrmPersonDto> people, String currencyCode) { }

    public record CrmPersonDto(String code, String name) { }

    /** Also replaces the details of an existing account. */
    public record CreateAccountRequest(String name, String industry, String email, String phone, String website, String owner, String customerCode) {
        CrmAccount.Details details() { return new CrmAccount.Details(name, industry, email, phone, website, owner, customerCode); }
    }

    public record AccountDto(UUID id, String name, String industry, String email, String phone, String website, String owner, String customerCode, String createdBy,
                           OffsetDateTime createdAt) {
        static AccountDto of(CrmAccount a) {
            return new AccountDto(a.getId(), a.getName(), a.getIndustry(), a.getEmail(), a.getPhone(), a.getWebsite(), a.getOwner(), a.getCustomerCode(), a.getCreatedBy(),
                a.getCreatedAt());
        }
    }

    public record CreateContactRequest(UUID accountId, String fullName, String jobTitle, String email, String phone) { }

    public record UpdateContactRequest(String fullName, String jobTitle, String email, String phone) { }

    public record ContactDto(UUID id, UUID accountId, String fullName, String jobTitle, String email, String phone) {
        static ContactDto of(Contact c) {
            return new ContactDto(c.getId(), c.getAccountId(), c.getFullName(), c.getJobTitle(), c.getEmail(), c.getPhone());
        }
    }

    /** Also replaces the details of an open lead. */
    public record CreateLeadRequest(String fullName, String company, String email, String phone, String source, String owner, BigDecimal estimatedValue) {
        Lead.Details details() { return new Lead.Details(fullName, company, email, phone, source, owner, estimatedValue); }
    }

    public record DisqualifyLeadRequest(String reason) { }

    /** AccountId null: a new account is made from the lead's company (or name). OpportunityTitle null: no opportunity. Amount defaults to the lead's estimated value. */
    public record ConvertLeadRequest(UUID accountId, String opportunityTitle, BigDecimal amount, String currencyCode, LocalDate expectedClose) { }

    public record LeadDto(UUID id, String number, String fullName, String company, String email, String phone, String source, String owner, BigDecimal estimatedValue,
                           LeadStatus status, String disqualifyReason, UUID accountId, UUID contactId, UUID opportunityId, OffsetDateTime createdAt) {
        static LeadDto of(Lead l) {
            return new LeadDto(l.getId(), l.getNumber(), l.getFullName(), l.getCompany(), l.getEmail(), l.getPhone(), l.getSource(), l.getOwner(), l.getEstimatedValue(),
                l.getStatus(), l.getDisqualifyReason(), l.getAccountId(), l.getContactId(), l.getOpportunityId(), l.getCreatedAt());
        }
    }

    public record CreateOpportunityRequest(@NotNull UUID accountId, String title, @NotNull BigDecimal amount, String currencyCode, @NotNull OpportunityStage stage, Integer probability,
                                           LocalDate expectedClose, String owner) {
        Opportunity.Details details() { return new Opportunity.Details(title, amount, currencyCode, probability, expectedClose, owner); }
    }

    /** probability null: the usual one of its stage. */
    public record UpdateOpportunityRequest(String title, @NotNull BigDecimal amount, String currencyCode, Integer probability, LocalDate expectedClose, String owner) {
        Opportunity.Details details() { return new Opportunity.Details(title, amount, currencyCode, probability, expectedClose, owner); }
    }

    public record MoveStageRequest(@NotNull OpportunityStage stage, Integer probability, String note) { }

    public record WinOpportunityRequest(String note) { }

    public record LoseOpportunityRequest(String reason) { }

    public record StageChangeDto(OpportunityStage fromStage, OpportunityStage toStage, LocalDate changedOn, String note, String createdBy) {
        static StageChangeDto of(OpportunityStageChange h) { return new StageChangeDto(h.getFromStage(), h.getToStage(), h.getChangedOn(), h.getNote(), h.getCreatedBy()); }
    }

    public record OpportunityDto(UUID id, String number, UUID accountId, String accountName, String title, BigDecimal amount, String currencyCode, OpportunityStage stage, int probability,
                                 BigDecimal weightedAmount, LocalDate expectedClose, String owner, LocalDate closedOn, String lostReason, List<StageChangeDto> history) {
        static OpportunityDto of(Opportunity o, Map<UUID, String> names) {
            return new OpportunityDto(o.getId(), o.getNumber(), o.getAccountId(), names.getOrDefault(o.getAccountId(), ""), o.getTitle(), o.getAmount(), o.getCurrencyCode(), o.getStage(),
                o.getProbability(), o.weightedAmount(), o.getExpectedClose(), o.getOwner(), o.getClosedOn(), o.getLostReason(), o.getHistory().stream().map(StageChangeDto::of).toList());
        }
    }

    public record PipelineRowDto(OpportunityStage stage, String currencyCode, int count, BigDecimal amount, BigDecimal weightedAmount) { }

    public record CreateActivityRequest(@NotNull ActivityKind kind, String subject, String notes, LocalDate dueOn, String assignedTo, UUID leadId, UUID accountId, UUID opportunityId) {
        Activity.About about() { return new Activity.About(leadId, accountId, opportunityId); }
    }

    public record UpdateActivityRequest(String subject, String notes, LocalDate dueOn, String assignedTo) { }

    public record CompleteActivityRequest(LocalDate doneOn, String outcome) { }

    /** about: the name of the lead, account or opportunity. */
    public record ActivityDto(UUID id, ActivityKind kind, String subject, String notes, LocalDate dueOn, String assignedTo, UUID leadId, UUID accountId, UUID opportunityId, LocalDate doneOn,
                              String outcome, boolean overdue, String about) {
        static ActivityDto of(Activity a, LocalDate today, Map<UUID, String> names) {
            return new ActivityDto(a.getId(), a.getKind(), a.getSubject(), a.getNotes(), a.getDueOn(), a.getAssignedTo(), a.getLeadId(), a.getAccountId(), a.getOpportunityId(), a.getDoneOn(),
                a.getOutcome(), a.isOverdue(today), names.getOrDefault(a.aboutId(), ""));
        }
    }

    public record CreateTicketRequest(UUID accountId, UUID contactId, String subject, String description, String category, @NotNull TicketPriority priority, String assignedTo) { }

    public record AssignTicketRequest(String assignedTo) { }

    public record TicketCommentRequest(String body, boolean isInternal) { }

    public record ResolveTicketRequest(String resolution) { }

    public record ReopenTicketRequest(String reason) { }

    public record TicketCommentDto(String body, boolean isInternal, OffsetDateTime writtenAt, String createdBy) {
        static TicketCommentDto of(TicketComment c) { return new TicketCommentDto(c.getBody(), c.isInternal(), c.getWrittenAt(), c.getCreatedBy()); }
    }

    public record TicketDto(UUID id, String number, UUID accountId, String accountName, UUID contactId, String contactName, String subject, String description, String category,
                            TicketPriority priority, TicketStatus status, String assignedTo, OffsetDateTime openedAt, OffsetDateTime dueAt, OffsetDateTime resolvedAt, String resolution,
                            boolean overdue, List<TicketCommentDto> comments) {
        static TicketDto of(Ticket t, OffsetDateTime now, Map<UUID, String> names) {
            return new TicketDto(t.getId(), t.getNumber(), t.getAccountId(), names.get(t.getAccountId()), t.getContactId(), names.get(t.getContactId()), t.getSubject(), t.getDescription(),
                t.getCategory(), t.getPriority(), t.getStatus(), t.getAssignedTo(), t.getOpenedAt(), t.getDueAt(), t.getResolvedAt(), t.getResolution(), t.isOverdue(now),
                t.getComments().stream().map(TicketCommentDto::of).toList());
        }
    }
}
