package com.zen36.projects.application;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.projects.application.ProjectDtos.*;
import com.zen36.projects.domain.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.TreeMap;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Billing through receivables: time and costs, and milestones of a fixed price. */
@Service
@Transactional
public class ProjectBillingService {

    private final Store store;
    private final ProjectService projects;
    private final Receivables receivables;

    ProjectBillingService(Store store, ProjectService projects, Receivables receivables) {
        this.store = store;
        this.projects = projects;
        this.receivables = receivables;
    }

    /**
     * Invoices approved billable time (one line per person and rate) and billable costs (one line per type) dated up to a day on a time-and-materials project. Safe
     * to retry: the AR invoice is found by its reference.
     */
    public ProjectInvoiceDto bill(String code, BillProjectRequest r) {
        var p = projects.locked(code);
        if (p.getBilling() != BillingMethod.TimeAndMaterials || p.getStatus() == ProjectStatus.Closed) {
            throw PrjErrors.rule("not_billable", "Project " + p.getCode() + " is not an open time-and-materials project.").toException();
        }
        var upTo = r.upTo() == null ? ProjectService.today() : r.upTo();
        var open = projects.unbilled(p, upTo);
        if (open.total().signum() <= 0) {
            throw PrjErrors.rule("nothing_to_bill", "Project " + p.getCode() + " has nothing approved to bill up to " + upTo + ".").toException();
        }
        var invoice = invoice(p, ProjectInvoiceKind.TimeAndMaterials, p.getName() + ": time and costs up to " + upTo, lines(p, open), open.total(), upTo);
        open.time().forEach(t -> t.invoiced(invoice.getInvoiceNumber()));
        open.costs().forEach(c -> c.invoiced(invoice.getInvoiceNumber()));
        store.flush();
        return dto(invoice, p);
    }

    private record PersonRate(String person, BigDecimal rate) { }

    private static List<Receivables.Line> lines(Project p, ProjectService.Unbilled open) {
        var time = open.time().stream().collect(Collectors.groupingBy(t -> new PersonRate(t.getPerson(), t.getBillRate()), LinkedHashMap::new, Collectors.toList()));
        var costs = open.costs().stream().collect(Collectors.groupingBy(ProjectCost::getType, TreeMap::new, Collectors.toList()));
        return Stream.concat(
            time.entrySet().stream().sorted(Comparator.comparing(g -> g.getKey().person())).map(g -> new Receivables.Line(p.getCode() + " time: " + g.getKey().person(), p.getIncomeAccountCode(),
                ProjectService.sum(g.getValue().stream().map(TimeEntry::getHours)), g.getKey().rate(), p.getTaxCode())),
            costs.entrySet().stream().map(g -> new Receivables.Line(p.getCode() + " " + g.getKey().name().toLowerCase(Locale.ROOT) + " costs", p.getIncomeAccountCode(), BigDecimal.ONE,
                ProjectService.sum(g.getValue().stream().map(ProjectCost::getBillAmount)), p.getTaxCode()))).toList();
    }

    public ProjectInvoiceDto invoiceMilestone(String code, UUID id) {
        var p = projects.locked(code);
        var m = ProjectService.milestone(p, id);
        if (m.getStatus() != MilestoneStatus.Reached || p.getStatus() == ProjectStatus.Closed) {
            throw PrjErrors.rule("milestone_state", "Milestone " + m.getSequence() + " is " + m.getStatus() + ": only a reached milestone is invoiced.").toException();
        }
        var what = "milestone " + m.getSequence();
        var invoice = invoice(p, ProjectInvoiceKind.Milestone, p.getName() + ": " + what + " " + m.getName(),
            List.of(new Receivables.Line(p.getCode() + " " + what + ": " + m.getName(), p.getIncomeAccountCode(), BigDecimal.ONE, m.getAmount(), p.getTaxCode())), m.getAmount(), null);
        m.invoiced(invoice.getInvoiceNumber());
        store.flush();
        return dto(invoice, p);
    }

    private ProjectInvoice invoice(Project p, ProjectInvoiceKind kind, String description, List<Receivables.Line> lines, BigDecimal amount, LocalDate upTo) {
        var sequence = projects.invoices(p).stream().mapToInt(ProjectInvoice::getSequence).max().orElse(0) + 1;
        var reference = "PRJ-" + p.getCode() + "-" + sequence;
        var today = ProjectService.today();
        var existing = receivables.findInvoice(p.getCustomerCode(), reference);
        var number = existing != null ? existing.number()
            : receivables.createInvoice(new Receivables.CreateInvoiceCommand(p.getCustomerCode(), today, reference, description, lines, "prj")).number();
        var invoice = new ProjectInvoice(p.getId(), sequence, reference, kind, number, amount, today, upTo);
        store.add(invoice);
        return invoice;
    }

    /** Billable projects not closed yet, with what can be invoiced now. */
    @Transactional(readOnly = true)
    public List<BillingSummaryDto> billingList() {
        var names = projects.customerNames();
        return projects.visible(List.of(ProjectStatus.Active, ProjectStatus.OnHold, ProjectStatus.Completed)).stream().filter(p -> p.getBilling() != BillingMethod.NonBillable)
            .map(p -> new BillingSummaryDto(p.getCode(), p.getName(), p.getCustomerCode(), ProjectService.nameOf(names, p), p.getBilling(), p.getStatus(),
                projects.billed(p), projects.unbilled(p, null).total().add(p.reachedAmount()))).toList();
    }

    /** What billing this project up to a date would invoice, and what was invoiced before. */
    @Transactional(readOnly = true)
    public ProjectBillingDto billing(String code, LocalDate upTo) {
        var p = projects.project(code);
        if (p.getBilling() == BillingMethod.NonBillable) {
            throw PrjErrors.rule("not_billable", "Project " + p.getCode() + " is not billed to a customer.").toException();
        }
        var to = upTo == null ? ProjectService.today() : upTo;
        var open = p.getBilling() == BillingMethod.TimeAndMaterials ? projects.unbilled(p, to) : new ProjectService.Unbilled(List.of(), List.of());
        return new ProjectBillingDto(p.getCode(), p.getName(), p.getCustomerCode(), ProjectService.nameOf(projects.customerNames(), p), p.getBilling(), p.getStatus(), p.getContractValue(), p.getTaxCode(),
            to, lines(p, open).stream().map(l -> new ProjectBillLineDto(l.description(), l.quantity(), l.unitPrice(), l.quantity().multiply(l.unitPrice()).setScale(2, RoundingMode.HALF_UP))).toList(),
            open.total(), ProjectService.milestones(p), invoiceDtos(p));
    }

    @Transactional(readOnly = true)
    public List<ProjectInvoiceDto> invoices(String code) { return invoiceDtos(projects.project(code)); }

    /** Finance rejected the invoice: its hours and costs, or its milestone, can be billed again. The invoice stays on record. */
    public ProjectInvoiceDto free(String code, int sequence) {
        var p = projects.locked(code);
        var invoice = projects.invoices(p).stream().filter(i -> i.getSequence() == sequence).findFirst()
            .orElseThrow(() -> PrjErrors.notFound("Invoice", p.getCode() + " " + sequence).toException());
        var ar = receivables.findInvoice(p.getCustomerCode(), invoice.getReference());
        if (invoice.getRejectedOn() != null || ar == null || !ar.rejected()) {
            throw PrjErrors.rule("invoice_not_rejected", "Invoice " + invoice.getInvoiceNumber() + " can be billed again only once, and only after it was rejected.").toException();
        }
        invoice.reject(ProjectService.today());
        store.list(TimeEntry.class, "select t from TimeEntry t where t.projectId = ?1 and t.invoiceNumber = ?2", p.getId(), invoice.getInvoiceNumber()).forEach(TimeEntry::free);
        store.list(ProjectCost.class, "select c from ProjectCost c where c.projectId = ?1 and c.invoiceNumber = ?2", p.getId(), invoice.getInvoiceNumber()).forEach(ProjectCost::free);
        p.getMilestones().stream().filter(m -> invoice.getInvoiceNumber().equals(m.getInvoiceNumber())).forEach(Milestone::free);
        store.flush();
        return dto(invoice, p);
    }

    private List<ProjectInvoiceDto> invoiceDtos(Project p) { return projects.invoices(p).stream().map(i -> dto(i, p)).toList(); }

    private ProjectInvoiceDto dto(ProjectInvoice i, Project p) {
        var ar = receivables.findInvoice(p.getCustomerCode(), i.getReference());
        return new ProjectInvoiceDto(i.getSequence(), i.getReference(), i.getKind(), i.getInvoiceNumber(), i.getAmount(), i.getInvoiceDate(), i.getUpTo(), ar == null ? null : ar.invoiceId(),
            ar != null && ar.posted(), i.getRejectedOn() != null || ar != null && ar.rejected(), i.getRejectedOn() == null && ar != null && ar.rejected());
    }
}
