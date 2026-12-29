package com.zen36.crm.api;

import com.zen36.crm.application.CrmDtos.*;
import com.zen36.crm.application.CrmService;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The CRM routes of the contract. */
public final class CrmControllers {

    private CrmControllers() { }

    @RestController
    @RequestMapping("/api/v1/crm/choices")
    public static class CrmChoices {

        private final CrmService crm;

        public CrmChoices(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public CrmChoicesDto get() { return crm.choices(); }
    }

    @RestController
    @RequestMapping("/api/v1/crm/accounts")
    public static class CrmAccounts {

        private final CrmService crm;

        public CrmAccounts(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public List<AccountDto> list(@RequestParam(required = false) String search) { return crm.listAccounts(search); }

        @GetMapping("/{id}")
        @RequirePermission("crm.accounts.view")
        public AccountDto get(@PathVariable UUID id) { return crm.getAccount(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("crm.accounts.manage")
        public AccountDto create(@Valid @RequestBody CreateAccountRequest request) { return crm.createAccount(request); }

        @PutMapping("/{id}")
        @RequirePermission("crm.accounts.manage")
        public AccountDto update(@PathVariable UUID id, @Valid @RequestBody CreateAccountRequest request) { return crm.updateAccount(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/crm/contacts")
    public static class Contacts {

        private final CrmService crm;

        public Contacts(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public List<ContactDto> list(@RequestParam(required = false) UUID accountId) { return crm.listContacts(accountId); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("crm.accounts.manage")
        public ContactDto create(@Valid @RequestBody CreateContactRequest request) { return crm.createContact(request); }

        @PutMapping("/{id}")
        @RequirePermission("crm.accounts.manage")
        public ContactDto update(@PathVariable UUID id, @Valid @RequestBody UpdateContactRequest request) { return crm.updateContact(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/crm/leads")
    public static class Leads {

        private final CrmService crm;

        public Leads(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public List<LeadDto> list(@RequestParam(defaultValue = "false") boolean openOnly) { return crm.listLeads(openOnly); }

        @GetMapping("/{id}")
        @RequirePermission("crm.accounts.view")
        public LeadDto get(@PathVariable UUID id) { return crm.getLead(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("crm.leads.manage")
        public LeadDto create(@Valid @RequestBody CreateLeadRequest request) { return crm.createLead(request); }

        @PutMapping("/{id}")
        @RequirePermission("crm.leads.manage")
        public LeadDto update(@PathVariable UUID id, @Valid @RequestBody CreateLeadRequest request) { return crm.updateLead(id, request); }

        @PostMapping("/{id}/qualify")
        @RequirePermission("crm.leads.manage")
        public LeadDto qualify(@PathVariable UUID id) { return crm.qualifyLead(id); }

        @PostMapping("/{id}/disqualify")
        @RequirePermission("crm.leads.manage")
        public LeadDto disqualify(@PathVariable UUID id, @Valid @RequestBody DisqualifyLeadRequest request) { return crm.disqualifyLead(id, request); }

        /** Make (or reuse) the account, add the contact and optionally an opportunity, in one transaction. */
        @PostMapping("/{id}/convert")
        @RequirePermission("crm.leads.manage")
        public LeadDto convert(@PathVariable UUID id, @Valid @RequestBody ConvertLeadRequest request) { return crm.convertLead(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/crm/opportunities")
    public static class Opportunities {

        private final CrmService crm;

        public Opportunities(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public List<OpportunityDto> list(@RequestParam(required = false) UUID accountId, @RequestParam(defaultValue = "false") boolean openOnly) {
            return crm.listOpportunities(accountId, openOnly);
        }

        @GetMapping("/{id}")
        @RequirePermission("crm.accounts.view")
        public OpportunityDto get(@PathVariable UUID id) { return crm.getOpportunity(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("crm.opportunities.manage")
        public OpportunityDto create(@Valid @RequestBody CreateOpportunityRequest request) { return crm.createOpportunity(request); }

        @PutMapping("/{id}")
        @RequirePermission("crm.opportunities.manage")
        public OpportunityDto update(@PathVariable UUID id, @Valid @RequestBody UpdateOpportunityRequest request) { return crm.updateOpportunity(id, request); }

        @PostMapping("/{id}/stage")
        @RequirePermission("crm.opportunities.manage")
        public OpportunityDto stage(@PathVariable UUID id, @Valid @RequestBody MoveStageRequest request) { return crm.moveStage(id, request); }

        @PostMapping("/{id}/win")
        @RequirePermission("crm.opportunities.manage")
        public OpportunityDto win(@PathVariable UUID id, @RequestBody(required = false) WinOpportunityRequest request) { return crm.win(id, request); }

        @PostMapping("/{id}/lose")
        @RequirePermission("crm.opportunities.manage")
        public OpportunityDto lose(@PathVariable UUID id, @Valid @RequestBody LoseOpportunityRequest request) { return crm.lose(id, request); }

        /** Open opportunities by stage and currency: count, amount, probability-weighted amount. */
        @GetMapping("/pipeline")
        @RequirePermission("crm.accounts.view")
        public List<PipelineRowDto> pipeline() { return crm.pipeline(); }
    }

    @RestController
    @RequestMapping("/api/v1/crm/activities")
    public static class Activities {

        private final CrmService crm;

        public Activities(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public List<ActivityDto> list(@RequestParam(required = false) UUID leadId, @RequestParam(required = false) UUID accountId,
            @RequestParam(required = false) UUID opportunityId, @RequestParam(defaultValue = "false") boolean openOnly) {
            return crm.listActivities(leadId, accountId, opportunityId, openOnly);
        }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("crm.activities.manage")
        public ActivityDto create(@Valid @RequestBody CreateActivityRequest request) { return crm.createActivity(request); }

        @PutMapping("/{id}")
        @RequirePermission("crm.activities.manage")
        public ActivityDto update(@PathVariable UUID id, @Valid @RequestBody UpdateActivityRequest request) { return crm.updateActivity(id, request); }

        @PostMapping("/{id}/complete")
        @RequirePermission("crm.activities.manage")
        public ActivityDto complete(@PathVariable UUID id, @Valid @RequestBody CompleteActivityRequest request) { return crm.completeActivity(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/crm/tickets")
    public static class Tickets {

        private final CrmService crm;

        public Tickets(CrmService crm) { this.crm = crm; }

        @GetMapping
        @RequirePermission("crm.accounts.view")
        public List<TicketDto> list(@RequestParam(required = false) UUID accountId, @RequestParam(defaultValue = "false") boolean openOnly) {
            return crm.listTickets(accountId, openOnly);
        }

        @GetMapping("/{id}")
        @RequirePermission("crm.accounts.view")
        public TicketDto get(@PathVariable UUID id) { return crm.getTicket(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("crm.tickets.manage")
        public TicketDto create(@Valid @RequestBody CreateTicketRequest request) { return crm.createTicket(request); }

        @PostMapping("/{id}/assign")
        @RequirePermission("crm.tickets.manage")
        public TicketDto assign(@PathVariable UUID id, @Valid @RequestBody AssignTicketRequest request) { return crm.assignTicket(id, request); }

        @PostMapping("/{id}/comments")
        @RequirePermission("crm.tickets.manage")
        public TicketDto comment(@PathVariable UUID id, @Valid @RequestBody TicketCommentRequest request) { return crm.commentTicket(id, request); }

        @PostMapping("/{id}/resolve")
        @RequirePermission("crm.tickets.manage")
        public TicketDto resolve(@PathVariable UUID id, @Valid @RequestBody ResolveTicketRequest request) { return crm.resolveTicket(id, request); }

        @PostMapping("/{id}/reopen")
        @RequirePermission("crm.tickets.manage")
        public TicketDto reopen(@PathVariable UUID id, @Valid @RequestBody ReopenTicketRequest request) { return crm.reopenTicket(id, request); }

        @PostMapping("/{id}/close")
        @RequirePermission("crm.tickets.manage")
        public TicketDto close(@PathVariable UUID id) { return crm.closeTicket(id); }
    }
}
