package com.zen36.tax.application;


import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.ledger.contracts.TaxRegister.TaxDocument;
import com.zen36.sharedkernel.Checks;
import com.zen36.sharedkernel.Error.DomainException;
import com.zen36.tax.application.EtimsGateway.Invoice;
import com.zen36.tax.application.EtimsGateway.InvoiceLine;
import com.zen36.tax.application.TaxDtos.*;
import com.zen36.tax.domain.EtimsDocument;
import com.zen36.tax.domain.EtimsStatus;
import com.zen36.tax.domain.TaxErrors;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Sales invoices to the tax authority's e-invoicing (KRA eTIMS). */
@Service
public class EtimsService {

    private static final int PER_RUN = 200;

    private final Store store;
    private final TaxRegister register;
    private final EtimsGateway gateway;
    private final OwnTransaction ownTransaction;
    private final Live<TaxOptions> options;

    EtimsService(Store store, TaxRegister register, EtimsGateway gateway, OwnTransaction ownTransaction, Live<TaxOptions> options) {
        this.store = store;
        this.register = register;
        this.gateway = gateway;
        this.ownTransaction = ownTransaction;
        this.options = options;
    }

    public EtimsSetupDto setup() { return new EtimsSetupDto(gateway.enabled(), gateway.simulated(), Checks.clean(options.get().pin()), maxAttempts()); }

    /** Gives documents that failed as often as allowed a fresh set of attempts. */
    @Transactional
    public EtimsRetryResultDto retry() {
        var stuck = store.list(EtimsDocument.class, "select e from EtimsDocument e where e.status = ?1 and e.attempts >= ?2", EtimsStatus.Failed, maxAttempts());
        stuck.forEach(EtimsDocument::retry);
        return new EtimsRetryResultDto(stuck.size());
    }

    /** Queues posted sales invoices dated from..to that are not queued yet. */
    @Transactional
    public EtimsQueueResultDto queue(QueueEtimsRequest r) {
        if (r.to().isBefore(r.from()) || ChronoUnit.DAYS.between(r.from(), r.to()) > 366) {
            throw TaxErrors.invalid("Queue: from on or before to, at most a year.").toException();
        }
        // Credit notes go to eTIMS as another kind of receipt: not built yet.
        var sales = register.taxDocuments(r.from(), r.to()).stream().filter(d -> d.kind() == TaxRegister.Kind.Sale && !d.isNote()).toList();
        var queued = store.list(EtimsDocument.class, "select e from EtimsDocument e where e.documentNumber in ?1", sales.stream().map(TaxDocument::number).toList()).stream()
            .map(EtimsDocument::getDocumentNumber).collect(Collectors.toSet());
        for (var s : sales) {
            if (!queued.contains(s.number())) {
                store.add(new EtimsDocument(s.number(), s.date(), s.partyName(), s.partyPin(), total(s, TaxRegister.TaxLine::net), total(s, TaxRegister.TaxLine::tax)));
            }
        }
        store.flushOr(TaxErrors.exists("eTIMS document", "of this period"));
        return new EtimsQueueResultDto(sales.size() - queued.size(), queued.size());
    }

    /** Sends pending and failed documents (below the attempt limit), oldest first, up to 200 a run. Each is saved on its own: a crash keeps what was sent. */
    public EtimsSendResultDto send() {
        if (!gateway.enabled()) {
            throw TaxErrors.ETIMS_OFF.toException();
        }
        var due = store.top(EtimsDocument.class, PER_RUN, "select e from EtimsDocument e where e.status <> ?1 and e.attempts < ?2 order by e.date, e.documentNumber", EtimsStatus.Sent, maxAttempts());
        var posted = new HashMap<LocalDate, Map<String, TaxDocument>>();
        var sent = 0;
        var errors = new ArrayList<String>();
        for (var next : due) {
            var invoice = posted.computeIfAbsent(next.getDate(), day -> register.taxDocuments(day, day).stream().filter(d -> d.kind() == TaxRegister.Kind.Sale)
                .collect(Collectors.toMap(TaxDocument::number, Function.identity()))).get(next.getDocumentNumber());
            var error = ownTransaction.run(() -> sendOne(next.getId(), invoice));
            if (error == null) {
                sent++;
            } else {
                errors.add(next.getDocumentNumber() + ": " + error);
            }
        }
        return new EtimsSendResultDto(sent, errors.size(), errors);
    }

    /** Null when it went well. */
    private String sendOne(UUID id, TaxDocument invoice) {
        var document = store.lock(EtimsDocument.class, id);
        if (document.getStatus() == EtimsStatus.Sent) {
            return null; // someone else sent it in the meantime
        }
        if (invoice == null) {
            document.failed("The invoice is no longer posted in the ledger.");
            return document.getLastError();
        }
        try {
            var receipt = gateway.send(new Invoice(options.get().pin(), invoice.number(), invoice.date(), invoice.partyName(), invoice.partyPin(),
                invoice.lines().stream().map(l -> new InvoiceLine(l.description(), l.taxCode(), l.taxRate(), l.net(), l.tax())).toList()));
            document.sent(receipt.controlNumber(), receipt.signature());
        } catch (DomainException refused) {
            document.failed(refused.error().message());
        }
        return document.getLastError();
    }

    @Transactional(readOnly = true)
    public List<EtimsDocumentDto> list(EtimsStatus status, LocalDate from, LocalDate to) {
        return store.list(EtimsDocument.class, "select e from EtimsDocument e where e.date between ?1 and ?2 order by e.date, e.documentNumber",
            from == null ? LocalDate.of(1, 1, 1) : from, to == null ? LocalDate.of(9999, 12, 31) : to).stream().filter(e -> status == null || e.getStatus() == status).map(EtimsDocumentDto::of).toList();
    }

    private int maxAttempts() { return options.get().etims().maxAttempts(); }

    private static BigDecimal total(TaxDocument d, Function<TaxRegister.TaxLine, BigDecimal> of) { return d.lines().stream().map(of).reduce(BigDecimal.ZERO, BigDecimal::add); }
}
