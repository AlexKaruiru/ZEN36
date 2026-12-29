package com.zen36.crm.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.crm.application.CrmDtos.*;
import com.zen36.crm.domain.*;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Objects;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Accounts, contacts, leads (qualify, disqualify, convert to account + contact + opportunity), the opportunity pipeline, activities and service tickets. CRM
 * posts nothing to the ledger; a won opportunity becomes a sales quote or order in Sales.
 */
// Not yet: campaigns, lead scoring and assignment rules, e-mail and calendar sync, won opportunity to Sales quote, AR customer creation, customer portal.
@Service
@Transactional
public class CrmService {

    /** Without it, an opportunity shows only to its owner and to who entered it; without an owner, to everyone. */
    private static final String ALL_OPPORTUNITIES = "crm.opportunities.view_all";
    /** The same rule as sees; ?1: who asks, null for who may see all. */
    private static final String VISIBLE = "(?1 is null or o.owner is null or lower(o.owner) = ?1 or lower(o.createdBy) = ?1)";

    private final Store store;
    private final DocumentNumbers numbers;
    private final UserDirectory users;
    private final Live<CrmOptions> options;

    CrmService(Store store, DocumentNumbers numbers, UserDirectory users, Live<CrmOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.users = users;
        this.options = options;
    }

    private static LocalDate today() { return BusinessTime.today(); }

    @Transactional(readOnly = true)
    public CrmChoicesDto choices() {
        return new CrmChoicesDto(users.activeUsers().stream().map(u -> new CrmPersonDto(u.userName(), u.displayName())).toList(), options.get().currencyCode());
    }

    // ---- Accounts and contacts

    @Transactional(readOnly = true)
    public List<AccountDto> listAccounts(String search) {
        var text = clean(search);
        var found = text == null ? store.list(CrmAccount.class, "select a from CrmAccount a order by a.name")
            : store.list(CrmAccount.class, "select a from CrmAccount a where lower(a.name) like lower(?1) order by a.name", "%" + text + "%");
        return found.stream().map(AccountDto::of).toList();
    }

    @Transactional(readOnly = true)
    public AccountDto getAccount(UUID id) { return AccountDto.of(account(id)); }

    private CrmAccount account(UUID id) { return found(store.find(CrmAccount.class, id), CrmErrors.accountNotFound(id)); }

    public AccountDto createAccount(CreateAccountRequest r) {
        var account = CrmAccount.create(r.details());
        add(account);
        store.flush();
        return AccountDto.of(account);
    }

    private void add(CrmAccount account) {
        checkName(account.getName(), account.getId());
        store.add(account);
        store.flushOr(CrmErrors.accountNameTaken(account.getName()));
    }

    /** No other account has it, whatever the capitals. */
    private void checkName(String name, UUID id) {
        if (name != null && store.first(CrmAccount.class, "select a from CrmAccount a where lower(a.name) = lower(?1) and a.id <> ?2", name, id) != null) {
            throw CrmErrors.accountNameTaken(name).toException();
        }
    }

    public AccountDto updateAccount(UUID id, CreateAccountRequest r) {
        var account = found(store.lock(CrmAccount.class, id), CrmErrors.accountNotFound(id));
        checkName(clean(r.name()), id); // before the change: a query would save it first
        account.change(r.details());
        store.flushOr(CrmErrors.accountNameTaken(account.getName()));
        return AccountDto.of(account);
    }

    @Transactional(readOnly = true)
    public List<ContactDto> listContacts(UUID accountId) {
        return store.list(Contact.class, "select c from Contact c where ?1 is null or c.accountId = ?1 order by c.fullName", accountId).stream().map(ContactDto::of).toList();
    }

    public ContactDto createContact(CreateContactRequest r) {
        if (r.accountId() != null) {
            account(r.accountId());
        }
        var contact = Contact.create(r.accountId(), r.fullName(), r.jobTitle(), r.email(), r.phone());
        store.add(contact);
        store.flush();
        return ContactDto.of(contact);
    }

    public ContactDto updateContact(UUID id, UpdateContactRequest r) {
        var contact = found(store.lock(Contact.class, id), CrmErrors.contactNotFound(id));
        contact.change(r.fullName(), r.jobTitle(), r.email(), r.phone());
        store.flush();
        return ContactDto.of(contact);
    }

    // ---- Leads

    @Transactional(readOnly = true)
    public List<LeadDto> listLeads(boolean openOnly) {
        var wanted = openOnly ? List.of(LeadStatus.New, LeadStatus.Qualified) : List.of(LeadStatus.values());
        return store.list(Lead.class, "select l from Lead l where l.status in ?1 order by l.number desc", wanted).stream().map(LeadDto::of).toList();
    }

    @Transactional(readOnly = true)
    public LeadDto getLead(UUID id) { return LeadDto.of(lead(id)); }

    private Lead lead(UUID id) { return found(store.find(Lead.class, id), CrmErrors.leadNotFound(id)); }

    public LeadDto createLead(CreateLeadRequest r) {
        var lead = Lead.create(numbers.next("crm", "LEAD", "LEAD"), r.details());
        store.add(lead);
        store.flush();
        return LeadDto.of(lead);
    }

    public LeadDto updateLead(UUID id, CreateLeadRequest r) { return withLead(id, l -> l.change(r.details())); }

    public LeadDto qualifyLead(UUID id) { return withLead(id, Lead::qualify); }

    public LeadDto disqualifyLead(UUID id, DisqualifyLeadRequest r) { return withLead(id, l -> l.disqualify(r.reason())); }

    /** At once: an account (existing or new), a contact and perhaps an opportunity, then the lead points at them. */
    public LeadDto convertLead(UUID id, ConvertLeadRequest r) {
        return withLead(id, lead -> {
            lead.checkOpen();
            var account = r.accountId() == null ? accountOf(lead) : account(r.accountId());
            var contact = Contact.create(account.getId(), lead.getFullName(), null, lead.getEmail(), lead.getPhone());
            store.add(contact);
            UUID opportunityId = null;
            if (clean(r.opportunityTitle()) != null) {
                var amount = r.amount() == null ? orZero(lead.getEstimatedValue()) : r.amount();
                var opportunity = Opportunity.create(numbers.next("crm", "OPP", "OPP"), account.getId(), OpportunityStage.Qualification,
                    new Opportunity.Details(r.opportunityTitle(), amount, r.currencyCode(), null, r.expectedClose(), lead.getOwner()));
                store.add(opportunity);
                opportunityId = opportunity.getId();
            }
            store.flush();
            lead.markConverted(account.getId(), contact.getId(), opportunityId);
        });
    }

    /** A new one. When its name is taken, the caller picks the existing account instead. */
    private CrmAccount accountOf(Lead lead) {
        var account = CrmAccount.create(new CrmAccount.Details(lead.accountName(), null, lead.getCompany() == null ? lead.getEmail() : null, lead.getPhone(), null, lead.getOwner(), null));
        add(account);
        return account;
    }

    private LeadDto withLead(UUID id, Consumer<Lead> work) {
        var lead = found(store.lock(Lead.class, id), CrmErrors.leadNotFound(id));
        work.accept(lead);
        store.flush();
        return LeadDto.of(lead);
    }

    // ---- Opportunities

    /** Null for who may see all. */
    private static String visibleTo() { return CurrentUser.get().has(ALL_OPPORTUNITIES) ? null : CurrentUser.userName().toLowerCase(Locale.ROOT); }

    private static boolean sees(Opportunity o) {
        var me = visibleTo();
        return me == null || o.getOwner() == null || o.getOwner().equalsIgnoreCase(me) || o.getCreatedBy().equalsIgnoreCase(me);
    }

    private Opportunity opportunity(UUID id) { return visible(store.find(Opportunity.class, id), id); }

    private static Opportunity visible(Opportunity opportunity, UUID id) { return found(opportunity == null || !sees(opportunity) ? null : opportunity, CrmErrors.opportunityNotFound(id)); }

    private List<Opportunity> opportunities(UUID accountId, boolean openOnly) {
        var wanted = Stream.of(OpportunityStage.values()).filter(s -> !openOnly || !s.isClosed()).toList();
        return store.list(Opportunity.class, "select o from Opportunity o where " + VISIBLE + " and (?2 is null or o.accountId = ?2) and o.stage in ?3 order by o.number desc", visibleTo(), accountId,
            wanted);
    }

    @Transactional(readOnly = true)
    public List<OpportunityDto> listOpportunities(UUID accountId, boolean openOnly) {
        var rows = opportunities(accountId, openOnly);
        var names = names(rows.stream().map(Opportunity::getAccountId));
        return rows.stream().map(o -> OpportunityDto.of(o, names)).toList();
    }

    @Transactional(readOnly = true)
    public OpportunityDto getOpportunity(UUID id) { return dto(opportunity(id)); }

    private OpportunityDto dto(Opportunity o) { return OpportunityDto.of(o, names(Stream.of(o.getAccountId()))); }

    public OpportunityDto createOpportunity(CreateOpportunityRequest r) {
        account(r.accountId());
        var opportunity = Opportunity.create(numbers.next("crm", "OPP", "OPP"), r.accountId(), r.stage(), r.details());
        store.add(opportunity);
        store.flush();
        return dto(opportunity);
    }

    public OpportunityDto updateOpportunity(UUID id, UpdateOpportunityRequest r) { return withOpportunity(id, o -> o.change(r.details())); }

    public OpportunityDto moveStage(UUID id, MoveStageRequest r) { return withOpportunity(id, o -> o.moveTo(r.stage(), r.probability(), today(), r.note())); }

    public OpportunityDto win(UUID id, WinOpportunityRequest r) { return withOpportunity(id, o -> o.win(today(), r == null ? null : r.note())); }

    public OpportunityDto lose(UUID id, LoseOpportunityRequest r) { return withOpportunity(id, o -> o.lose(today(), r.reason())); }

    private OpportunityDto withOpportunity(UUID id, Consumer<Opportunity> work) {
        var opportunity = visible(store.lock(Opportunity.class, id), id);
        work.accept(opportunity);
        store.flush();
        return dto(opportunity);
    }

    private record PipelineKey(OpportunityStage stage, String currencyCode) { }

    /** Open opportunities by stage and currency: amounts are never added across currencies. */
    @Transactional(readOnly = true)
    public List<PipelineRowDto> pipeline() {
        var groups = opportunities(null, true).stream().collect(Collectors.groupingBy(o -> new PipelineKey(o.getStage(), o.getCurrencyCode())));
        return groups.entrySet().stream().sorted(Map.Entry.comparingByKey(Comparator.comparing(PipelineKey::stage).thenComparing(PipelineKey::currencyCode)))
            .map(g -> new PipelineRowDto(g.getKey().stage(), g.getKey().currencyCode(), g.getValue().size(), sum(g.getValue(), Opportunity::getAmount), sum(g.getValue(), Opportunity::weightedAmount)))
            .toList();
    }

    private static BigDecimal sum(List<Opportunity> rows, Function<Opportunity, BigDecimal> amount) { return rows.stream().map(amount).reduce(BigDecimal.ZERO, BigDecimal::add); }

    // ---- Activities

    @Transactional(readOnly = true)
    public List<ActivityDto> listActivities(UUID leadId, UUID accountId, UUID opportunityId, boolean openOnly) {
        var rows = store.list(Activity.class, "select a from Activity a where (?2 is null or a.leadId = ?2) and (?3 is null or a.accountId = ?3) and (?4 is null or a.opportunityId = ?4)"
            + " and (?5 = false or a.doneOn is null) and (?1 is null or a.opportunityId is null or exists (select 1 from Opportunity o where o.id = a.opportunityId and " + VISIBLE + "))"
            + " order by case when a.doneOn is null then 0 else 1 end, a.dueOn", visibleTo(), leadId, accountId, opportunityId, openOnly);
        var names = names(rows.stream().map(Activity::aboutId));
        return rows.stream().map(a -> ActivityDto.of(a, today(), names)).toList();
    }

    public ActivityDto createActivity(CreateActivityRequest r) {
        var activity = Activity.create(r.kind(), r.about(), r.subject(), r.notes(), r.dueOn(), r.assignedTo(), today());
        if (r.leadId() != null) {
            lead(r.leadId());
        } else if (r.accountId() != null) {
            account(r.accountId());
        } else {
            opportunity(r.opportunityId());
        }
        store.add(activity);
        store.flush();
        return dto(activity);
    }

    private ActivityDto dto(Activity a) { return ActivityDto.of(a, today(), names(Stream.of(a.aboutId()))); }

    public ActivityDto updateActivity(UUID id, UpdateActivityRequest r) { return withActivity(id, a -> a.change(r.subject(), r.notes(), r.dueOn(), r.assignedTo())); }

    public ActivityDto completeActivity(UUID id, CompleteActivityRequest r) {
        return withActivity(id, a -> {
            if (r.doneOn() != null && r.doneOn().isAfter(today().plusDays(1))) { // a day ahead at most: the user's today may already be tomorrow in UTC
                throw CrmErrors.DONE_IN_FUTURE.toException();
            }
            a.complete(r.doneOn() == null ? today() : r.doneOn(), r.outcome());
        });
    }

    private ActivityDto withActivity(UUID id, Consumer<Activity> work) {
        var activity = found(store.lock(Activity.class, id), CrmErrors.activityNotFound(id));
        if (activity.getOpportunityId() != null && !sees(store.find(Opportunity.class, activity.getOpportunityId()))) {
            throw CrmErrors.activityNotFound(id).toException();
        }
        work.accept(activity);
        store.flush();
        return dto(activity);
    }

    // ---- Tickets

    @Transactional(readOnly = true)
    public List<TicketDto> listTickets(UUID accountId, boolean openOnly) {
        var wanted = openOnly ? List.of(TicketStatus.Open, TicketStatus.InProgress) : List.of(TicketStatus.values());
        var rows = store.list(Ticket.class, "select t from Ticket t where (?1 is null or t.accountId = ?1) and t.status in ?2 order by t.dueAt", accountId, wanted);
        var names = names(rows.stream().flatMap(t -> Stream.of(t.getAccountId(), t.getContactId())));
        return rows.stream().map(t -> TicketDto.of(t, OffsetDateTime.now(ZoneOffset.UTC), names)).toList();
    }

    @Transactional(readOnly = true)
    public TicketDto getTicket(UUID id) { return dto(found(store.find(Ticket.class, id), CrmErrors.ticketNotFound(id))); }

    private TicketDto dto(Ticket t) { return TicketDto.of(t, OffsetDateTime.now(ZoneOffset.UTC), names(Stream.of(t.getAccountId(), t.getContactId()))); }

    public TicketDto createTicket(CreateTicketRequest r) {
        if (r.accountId() != null) {
            account(r.accountId());
        }
        var contact = r.contactId() == null ? null : found(store.find(Contact.class, r.contactId()), CrmErrors.contactNotFound(r.contactId()));
        var contactsAccount = contact == null ? null : contact.getAccountId();
        if (r.accountId() != null && contactsAccount != null && !contactsAccount.equals(r.accountId())) {
            throw CrmErrors.CONTACT_OF_OTHER.toException();
        }
        var ticket = Ticket.create(numbers.next("crm", "TKT", "TKT"), new Ticket.From(r.accountId() == null ? contactsAccount : r.accountId(), r.contactId()), r.subject(), r.description(),
            r.category(), r.priority(), r.assignedTo(), options.get().resolveHours(r.priority()));
        store.add(ticket);
        store.flush();
        return dto(ticket);
    }

    public TicketDto assignTicket(UUID id, AssignTicketRequest r) { return withTicket(id, t -> t.assign(r.assignedTo())); }

    public TicketDto commentTicket(UUID id, TicketCommentRequest r) { return withTicket(id, t -> t.addComment(r.body(), r.isInternal())); }

    public TicketDto resolveTicket(UUID id, ResolveTicketRequest r) { return withTicket(id, t -> t.resolve(r.resolution())); }

    public TicketDto reopenTicket(UUID id, ReopenTicketRequest r) { return withTicket(id, t -> t.reopen(r.reason())); }

    public TicketDto closeTicket(UUID id) { return withTicket(id, Ticket::close); }

    private TicketDto withTicket(UUID id, Consumer<Ticket> work) {
        var ticket = found(store.lock(Ticket.class, id), CrmErrors.ticketNotFound(id));
        work.accept(ticket);
        store.flush();
        return dto(ticket);
    }

    // ---- Shared

    private static <T> T found(T record, Error missing) {
        if (record == null) {
            throw missing.toException();
        }
        return record;
    }

    /** Of accounts, contacts, leads and opportunities, whichever the ids are. */
    private Map<UUID, String> names(Stream<UUID> ids) {
        var wanted = ids.filter(Objects::nonNull).distinct().toList();
        var names = new HashMap<UUID, String>();
        if (!wanted.isEmpty()) {
            for (var from : List.of("name from CrmAccount", "fullName from Contact", "fullName from Lead", "title from Opportunity")) {
                store.list(Object[].class, "select x.id, x." + from + " x where x.id in ?1", wanted).forEach(r -> names.put((UUID) r[0], (String) r[1]));
            }
        }
        return names;
    }
}
