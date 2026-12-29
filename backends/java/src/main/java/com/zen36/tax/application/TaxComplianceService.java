package com.zen36.tax.application;


import static java.math.BigDecimal.ZERO;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Checks;
import com.zen36.sharedkernel.PayrollTaxSource;
import com.zen36.tax.application.TaxDtos.*;
import com.zen36.tax.domain.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Monthly obligations, the filing calendar, returns (prepare, file, pay) and withholding certificates. */
@Service
@Transactional
public class TaxComplianceService {

    private record Default(String code, String name, ObligationKind kind, int dueDay) { }

    private static final List<Default> KENYA = List.of(new Default("VAT", "Value added tax", ObligationKind.Vat, 20), new Default("PAYE", "Pay as you earn", ObligationKind.Manual, 9),
        new Default("NSSF", "NSSF contributions", ObligationKind.Manual, 9), new Default("SHIF", "Social health insurance", ObligationKind.Manual, 9),
        new Default("AHL", "Affordable housing levy", ObligationKind.Manual, 9), new Default("NITA", "Industrial training levy", ObligationKind.Manual, 9),
        new Default("WHT", "Withholding income tax", ObligationKind.WithholdingTax, 5), new Default("WHVAT", "Withholding VAT", ObligationKind.WithholdingVat, 5),
        new Default("TOT", "Turnover tax", ObligationKind.Manual, 20));

    /** A month's figures as the books give them now, and what is wrong with them. */
    private record Computed(VatFigures figures, List<String> warnings) { }

    private record Found(TaxReturn taxReturn, TaxObligation obligation) { }

    private final Store store;
    private final TaxRegister register;
    private final Live<TaxOptions> options;
    private final List<PayrollTaxSource> payroll;

    TaxComplianceService(Store store, TaxRegister register, Live<TaxOptions> options, List<PayrollTaxSource> payroll) {
        this.store = store;
        this.register = register;
        this.options = options;
        this.payroll = payroll;
    }

    // ---- Obligations and their calendar

    @Transactional(readOnly = true)
    public List<ObligationDto> obligations() { return allObligations().stream().map(ObligationDto::of).toList(); }

    public ObligationDto createObligation(CreateObligationRequest r) {
        var obligation = TaxObligation.create(r.code(), r.name(), r.kind(), r.dueDay(), r.startsOn());
        store.add(obligation);
        store.flushOr(TaxErrors.exists("Obligation", obligation.getCode()));
        return ObligationDto.of(obligation);
    }

    public ObligationDto updateObligation(String code, UpdateObligationRequest r) {
        var obligation = obligation(code);
        obligation.update(r.name(), r.dueDay(), r.isActive(), r.startsOn());
        return ObligationDto.of(obligation);
    }

    /** Adds the usual Kenyan monthly obligations that are missing. */
    public List<ObligationDto> addKenyaDefaults(LocalDate startsOn) {
        var existing = allObligations().stream().map(TaxObligation::getCode).collect(Collectors.toSet());
        KENYA.stream().filter(d -> !existing.contains(d.code())).forEach(d -> store.add(TaxObligation.create(d.code(), d.name(), d.kind(), d.dueDay(), startsOn)));
        store.flush();
        return obligations();
    }

    /**
     * Every active obligation for each month of the year it is filed for, and months that have a return anyway: Filed or Paid, Overdue (past
     * due, not filed), Due (month ended, not yet due) or Upcoming. year null = this year.
     */
    @Transactional(readOnly = true)
    public List<CalendarEntryDto> calendar(Integer wanted) {
        var today = today();
        var year = wanted == null ? today.getYear() : wanted;
        if (wanted != null && badYear(year)) {
            throw TaxErrors.invalid("Year: 2000-2100, or leave it out for this year.").toException();
        }
        var obligations = allObligations();
        var returns = store.list(TaxReturn.class, "select r from TaxReturn r where r.year = ?1", year).stream().collect(Collectors.toMap(r -> r.getObligationCode() + ":" + r.getMonth(), r -> r));
        var result = new ArrayList<CalendarEntryDto>();
        for (var month = 1; month <= 12; month++) {
            for (var o : obligations) {
                var r = returns.get(o.getCode() + ":" + month);
                if (r == null && !(o.isActive() && o.covers(year, month))) {
                    continue;
                }
                var due = o.dueDate(year, month);
                var status = r != null && r.getStatus() != ReturnStatus.Draft ? r.getStatus().name() : today.isAfter(due) ? "Overdue" : today.isAfter(end(year, month)) ? "Due" : "Upcoming";
                result.add(new CalendarEntryDto(o.getCode(), o.getName(), TaxReturn.period(year, month), due, status, r == null ? null : r.getPayable(), r == null ? null : r.getAcknowledgementNo()));
            }
        }
        return result;
    }

    // ---- Returns

    @Transactional(readOnly = true)
    public List<TaxReturnDto> returns(int year) {
        var obligations = allObligations().stream().collect(Collectors.toMap(TaxObligation::getCode, o -> o));
        return store.list(TaxReturn.class, "select r from TaxReturn r where r.year = ?1 order by r.month desc, r.obligationCode", year).stream()
            .map(r -> TaxReturnDto.of(r, obligations.get(r.getObligationCode()), List.of(), false)).toList();
    }

    /** The posted invoices and bills behind a VAT return; empty for the other kinds. */
    @Transactional(readOnly = true)
    public List<ReturnDocumentDto> returnDocuments(String code, int year, int month) {
        if (find(code, year, month, false).obligation().getKind() != ObligationKind.Vat) {
            return List.of();
        }
        var rows = new ArrayList<ReturnDocumentDto>();
        for (var d : register.taxDocuments(LocalDate.of(year, month, 1), end(year, month))) {
            var perRate = new LinkedHashMap<String, List<TaxRegister.TaxLine>>();
            d.lines().stream().filter(l -> l.taxCode() != null)
                .forEach(l -> perRate.computeIfAbsent(l.taxCode() + " " + l.taxRate().stripTrailingZeros().toPlainString(), k -> new ArrayList<>()).add(l));
            for (var lines : perRate.values()) {
                rows.add(new ReturnDocumentDto(d.kind(), d.number(), d.partyInvoiceNumber(), d.date(), d.partyName(), d.partyPin(), lines.getFirst().taxCode(), lines.getFirst().taxRate(),
                    sum(lines, TaxRegister.TaxLine::net), sum(lines, TaxRegister.TaxLine::tax)));
            }
        }
        return rows;
    }

    /**
     * Works the return out (again, while Draft). VAT: posted sales and purchases of the month from the ledger, withholding VAT certificates
     * received in the month, and the previous month's filed credit carried forward.
     */
    public TaxReturnDto prepare(PrepareReturnRequest r) {
        var obligation = obligation(r.obligationCode());
        checkPeriod(r.year(), r.month());
        var period = TaxReturn.period(r.year(), r.month());
        if (!today().isAfter(end(r.year(), r.month()))) {
            throw TaxErrors.periodOpen(period).toException();
        }
        if (!obligation.covers(r.year(), r.month())) {
            throw TaxErrors.invalid(obligation.getCode() + " is filed from " + TaxReturn.period(obligation.getStartsOn().getYear(), obligation.getStartsOn().getMonthValue()) + ".").toException();
        }
        Computed computed;
        if (obligation.getKind() != ObligationKind.Manual) {
            computed = compute(obligation, r.year(), r.month());
        } else {
            var amount = r.amount() != null ? r.amount() : payrollOwes(obligation, r.year(), r.month());
            if (!TaxErrors.money(amount)) {
                throw TaxErrors.invalid(obligation.getCode() + " is entered by hand: give the amount (0 or more, 2 decimals).").toException();
            }
            computed = new Computed(VatFigures.amount(amount), List.of());
        }
        var found = taxReturn(obligation.getCode(), r.year(), r.month());
        var prepared = found == null ? new TaxReturn(obligation.getCode(), r.year(), r.month()) : store.lock(TaxReturn.class, found.getId());
        prepared.setFigures(computed.figures());
        if (found == null) {
            store.add(prepared);
        }
        store.flushOr(TaxErrors.exists("Return", obligation.getCode() + " " + period));
        return TaxReturnDto.of(prepared, obligation, computed.warnings(), false);
    }

    /** What payroll owes for a tax that is entered by hand, to start from. */
    @Transactional(readOnly = true)
    public PayrollAmountDto payrollAmount(String code, int year, int month) {
        var obligation = obligation(code);
        checkPeriod(year, month);
        return new PayrollAmountDto(payrollOwes(obligation, year, month));
    }

    @Transactional(readOnly = true)
    public TaxReturnDto getReturn(String code, int year, int month) { return read(find(code, year, month, false)); }

    public TaxReturnDto file(String code, int year, int month, FileReturnRequest request) {
        var found = find(code, year, month, true);
        var r = found.taxReturn();
        // What was sent to the tax authority must be what the books say now.
        if (r.getStatus() == ReturnStatus.Draft && read(found).changed()) {
            throw TaxErrors.figuresChanged(r.getObligationCode(), r.period()).toException();
        }
        r.file(request.acknowledgementNo(), CurrentUser.userName());
        store.flush();
        return TaxReturnDto.of(r, found.obligation(), List.of(), false);
    }

    public TaxReturnDto pay(String code, int year, int month, PayReturnRequest request) {
        var found = find(code, year, month, true);
        if (request.paidOn().isAfter(today())) {
            throw TaxErrors.invalid("The payment date cannot be in the future.").toException();
        }
        found.taxReturn().pay(request.paymentReference(), request.paidOn());
        store.flush();
        return read(found);
    }

    // ---- Withholding certificates

    public CertificateDto addCertificate(CreateCertificateRequest r) {
        if (r.date().isAfter(today())) {
            throw TaxErrors.invalid("A certificate cannot be dated in the future.").toException();
        }
        var certificate = WithholdingCertificate.create(r.direction(), r.kind(), r.certificateNo(), r.date(), r.partyPin(), r.partyName(), r.invoiceNumber(), r.grossAmount(), r.taxWithheld());
        checkNotFiled(certificate);
        store.add(certificate);
        store.flushOr(TaxErrors.exists("Certificate", certificate.getCertificateNo()));
        return CertificateDto.of(certificate);
    }

    /** For one entered wrongly: it no longer counts, the record stays. */
    public CertificateDto voidCertificate(UUID id, VoidCertificateRequest r) {
        var certificate = store.lock(WithholdingCertificate.class, id);
        if (certificate == null) {
            throw TaxErrors.notFound("Certificate", id.toString()).toException();
        }
        checkNotFiled(certificate);
        certificate.markVoid(r.reason(), CurrentUser.userName());
        store.flush();
        return CertificateDto.of(certificate);
    }

    /** Of a month, or of the whole year without one; voided ones too. */
    @Transactional(readOnly = true)
    public List<CertificateDto> certificates(int year, Integer month, CertificateDirection direction) {
        if (badYear(year) || month != null && (month < 1 || month > 12)) {
            throw TaxErrors.invalid("Year 2000-2100 and month 1-12, or no month for the whole year.").toException();
        }
        return store.list(WithholdingCertificate.class, "select c from WithholdingCertificate c where c.date between ?1 and ?2 order by c.date, c.certificateNo",
            LocalDate.of(year, month == null ? 1 : month, 1), end(year, month == null ? 12 : month)).stream().filter(c -> direction == null || c.getDirection() == direction).map(CertificateDto::of).toList();
    }

    // ---- Inside

    /** The figures as the ledger and the certificates give them now. */
    private Computed compute(TaxObligation obligation, int year, int month) {
        if (obligation.getKind() != ObligationKind.Vat) {
            var kind = obligation.getKind() == ObligationKind.WithholdingTax ? WithholdingKind.IncomeTax : WithholdingKind.Vat;
            return new Computed(VatFigures.amount(withheld(year, month, CertificateDirection.Issued, kind)), List.of());
        }
        var warnings = new ArrayList<String>();
        var before = LocalDate.of(year, month, 1).minusMonths(1);
        var previous = taxReturn(obligation.getCode(), before.getYear(), before.getMonthValue());
        var broughtForward = ZERO;
        if (previous != null && previous.getStatus() != ReturnStatus.Draft) {
            broughtForward = previous.getCreditCarriedForward();
        } else if (previous != null || obligation.getStartsOn() != null && obligation.covers(before.getYear(), before.getMonthValue())) {
            warnings.add("The " + TaxReturn.period(before.getYear(), before.getMonthValue()) + " return is not filed: its credit is not brought forward.");
        }
        var documents = register.taxDocuments(LocalDate.of(year, month, 1), end(year, month));
        var lines = documents.stream().flatMap(d -> d.lines().stream().map(l -> new VatCalculator.Line(d.kind() == TaxRegister.Kind.Sale, l.taxCode(), l.taxRate(), l.net(), l.tax()))).toList();
        var exempt = options.get().exemptTaxCodes().stream().map(c -> c.toUpperCase(Locale.ROOT)).collect(Collectors.toSet());
        var figures = VatCalculator.compute(lines, exempt, withheld(year, month, CertificateDirection.Received, WithholdingKind.Vat), broughtForward);
        var noPin = documents.stream().filter(d -> d.kind() == TaxRegister.Kind.Purchase && sum(d.lines(), TaxRegister.TaxLine::tax).signum() != 0 && Checks.clean(d.partyPin()) == null)
            .map(TaxRegister.TaxDocument::number).limit(20).toList();
        if (!noPin.isEmpty()) {
            warnings.add("Purchases with input VAT but no supplier PIN (needed in the purchases schedule): " + String.join(", ", noPin) + ".");
        }
        return new Computed(figures, warnings);
    }

    /** With what is wrong with a draft now, and whether the books have moved on since it was prepared or filed. */
    private TaxReturnDto read(Found found) {
        var r = found.taxReturn();
        if (found.obligation().getKind() == ObligationKind.Manual) {
            return TaxReturnDto.of(r, found.obligation(), List.of(), false);
        }
        var now = compute(found.obligation(), r.getYear(), r.getMonth());
        return TaxReturnDto.of(r, found.obligation(), r.getStatus() == ReturnStatus.Draft ? now.warnings() : List.of(), !now.figures().same(r.figures()));
    }

    private Found find(String code, int year, int month, boolean lock) {
        var r = taxReturn(code, year, month);
        if (r == null) {
            throw TaxErrors.notFound("Return", Checks.code(code) + " " + TaxReturn.period(year, month)).toException();
        }
        return new Found(lock ? store.lock(TaxReturn.class, r.getId()) : r, obligation(code));
    }

    /** Refused when the return this certificate counts (or would count) in is filed. */
    private void checkNotFiled(WithholdingCertificate c) {
        var received = c.getDirection() == CertificateDirection.Received;
        if (received && c.getKind() == WithholdingKind.IncomeTax) {
            return; // income tax withheld from us: a credit for the annual return
        }
        var usedBy = received ? ObligationKind.Vat : c.getKind() == WithholdingKind.Vat ? ObligationKind.WithholdingVat : ObligationKind.WithholdingTax;
        var filed = store.first(TaxReturn.class, "select r from TaxReturn r, TaxObligation o where o.code = r.obligationCode and o.kind = ?1 and r.year = ?2 and r.month = ?3 and r.status <> ?4",
            usedBy, c.getDate().getYear(), c.getDate().getMonthValue(), ReturnStatus.Draft);
        if (filed != null) {
            throw TaxErrors.returnFiled(filed.getObligationCode(), filed.period()).toException();
        }
    }

    private BigDecimal withheld(int year, int month, CertificateDirection direction, WithholdingKind kind) {
        return sum(store.list(WithholdingCertificate.class, "select c from WithholdingCertificate c where c.date between ?1 and ?2 and c.direction = ?3 and c.kind = ?4 and c.voidedAt is null",
            LocalDate.of(year, month, 1), end(year, month), direction, kind), WithholdingCertificate::getTaxWithheld);
    }

    /** Null: not a payroll tax, or nothing approved for that month. */
    private BigDecimal payrollOwes(TaxObligation obligation, int year, int month) {
        if (obligation.getKind() == ObligationKind.Manual) {
            for (var source : payroll) {
                var owed = source.owed(obligation.getCode(), year, month);
                if (owed != null) {
                    return owed;
                }
            }
        }
        return null;
    }

    private List<TaxObligation> allObligations() { return store.list(TaxObligation.class, "select o from TaxObligation o order by o.code"); }

    private TaxObligation obligation(String code) {
        var obligation = store.byCode(TaxObligation.class, Checks.code(code));
        if (obligation == null) {
            throw TaxErrors.notFound("Obligation", code).toException();
        }
        return obligation;
    }

    /** Null when that month has none. */
    private TaxReturn taxReturn(String code, int year, int month) {
        return store.first(TaxReturn.class, "select r from TaxReturn r where r.obligationCode = ?1 and r.year = ?2 and r.month = ?3", Checks.code(code), year, month);
    }

    private static void checkPeriod(int year, int month) {
        if (badYear(year) || month < 1 || month > 12) {
            throw TaxErrors.invalid("Period: a year and a month 1-12.").toException();
        }
    }

    private static boolean badYear(int year) { return year < 2000 || year > 2100; }

    private static LocalDate end(int year, int month) { return LocalDate.of(year, month, 1).plusMonths(1).minusDays(1); }

    private static LocalDate today() { return BusinessTime.today(); }

    private static <T> BigDecimal sum(List<T> rows, java.util.function.Function<T, BigDecimal> of) { return rows.stream().map(of).reduce(ZERO, BigDecimal::add); }
}
