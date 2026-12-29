package com.zen36.tax.application;

import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.date;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.money;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportParameter;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import com.zen36.ledger.contracts.TaxRegister.Kind;
import com.zen36.ledger.contracts.TaxRegister.TaxDocument;
import com.zen36.ledger.contracts.TaxRegister.TaxLine;
import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.tax.domain.EtimsDocument;
import com.zen36.tax.domain.TaxErrors;
import java.math.BigDecimal;
import java.time.YearMonth;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** VAT schedules shaped like the sections of the iTax return, withholding certificates and the filing calendar. */
@Component
@Transactional(readOnly = true)
class TaxReports implements ReportSource {

    private static final String PERMISSION = "tax.view";
    private static final ReportParameter YEAR = needed("year", "Year", ParameterType.Number);
    private static final ReportParameter MONTH = needed("month", "Month", ParameterType.Number);
    private static final List<ReportDefinition> REPORTS = List.of(
        new ReportDefinition("tax.vat_sales", "VAT sales schedule", "tax", PERMISSION, "Posted sales of a month with VAT: customer PIN, eTIMS control number, invoice, taxable value and VAT.",
            List.of(YEAR, MONTH), List.of(text("pin", "PIN of purchaser"), text("name", "Name of purchaser"), text("controlNumber", "eTIMS / CU invoice no"), date("date", "Invoice date"),
                text("invoice", "Invoice no"), text("description", "Description"), text("taxCode", "Tax code"), money("taxable", "Taxable value"), money("vat", "Amount of VAT"))),
        new ReportDefinition("tax.vat_purchases", "VAT purchases schedule", "tax", PERMISSION, "Posted purchases of a month with input VAT: supplier PIN, supplier invoice, taxable value and VAT.",
            List.of(YEAR, MONTH), List.of(text("pin", "PIN of supplier"), text("name", "Name of supplier"), date("date", "Invoice date"), text("invoice", "Supplier invoice no"),
                text("number", "Our bill no"), text("description", "Description"), text("taxCode", "Tax code"), money("taxable", "Taxable value"), money("vat", "Amount of VAT"))),
        new ReportDefinition("tax.withholding", "Withholding certificates", "tax", PERMISSION, "Withholding income tax and VAT certificates of a month, received and issued.",
            List.of(YEAR, MONTH), List.of(text("direction", "Direction"), text("kind", "Kind"), text("certificate", "Certificate no"), date("date", "Date"), text("pin", "PIN"),
                text("name", "Name"), text("invoice", "Invoice no"), money("gross", "Gross"), money("withheld", "Tax withheld"))),
        new ReportDefinition("tax.calendar", "Tax filing calendar", "tax", PERMISSION, "Every obligation per month of a year: due date and status (Filed, Paid, Due, Overdue, Upcoming).",
            List.of(YEAR), List.of(text("period", "Period"), text("obligation", "Obligation"), date("due", "Due"), text("status", "Status"), money("payable", "Payable"),
                text("acknowledgement", "Acknowledgement"))));

    /** What a document has under one tax code. */
    private record Taxed(TaxDocument document, String code, BigDecimal net, BigDecimal tax) {
        static Stream<Taxed> of(TaxDocument d) {
            return d.lines().stream().filter(l -> l.taxCode() != null).collect(Collectors.groupingBy(TaxLine::taxCode, LinkedHashMap::new, Collectors.toList())).entrySet().stream()
                .map(e -> new Taxed(d, e.getKey(), sum(e.getValue(), TaxLine::net), sum(e.getValue(), TaxLine::tax)));
        }

        private static BigDecimal sum(List<TaxLine> lines, Function<TaxLine, BigDecimal> amount) { return lines.stream().map(amount).reduce(BigDecimal.ZERO, BigDecimal::add); }
    }

    private final Store store;
    private final TaxRegister register;
    private final TaxComplianceService tax;

    TaxReports(Store store, TaxRegister register, TaxComplianceService tax) {
        this.store = store;
        this.register = register;
        this.tax = tax;
    }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        var year = args.number("year").intValue();
        if ("tax.calendar".equals(code)) {
            return ReportDataset.of(tax.calendar(year).stream().map(c -> row(c.period(), c.obligationCode(), c.dueDate(), c.status(), c.payable(), c.acknowledgementNo())));
        }
        var month = args.number("month").intValue();
        if (month < 1 || month > 12) {
            throw TaxErrors.invalid("Month: 1-12.").toException();
        }
        return switch (code) {
            case "tax.withholding" -> withholding(year, month);
            case "tax.vat_sales" -> sales(YearMonth.of(year, month));
            default -> purchases(YearMonth.of(year, month));
        };
    }

    private ReportDataset withholding(int year, int month) {
        var found = ReportDataset.of(tax.certificates(year, month, null).stream().filter(c -> c.voidedAt() == null)
            .map(c -> row(c.direction().name(), c.kind().name(), c.certificateNo(), c.date(), c.partyPin(), c.partyName(), c.invoiceNumber(), c.grossAmount(), c.taxWithheld())));
        return withSums(found);
    }

    /** The last two columns are amounts. */
    private static ReportDataset withSums(ReportDataset found) { return found.withTotals(null, null, null, null, null, null, null, found.sum(7), found.sum(8)); }

    private Stream<Taxed> taxed(YearMonth month, Kind kind) { return register.taxDocuments(month.atDay(1), month.atEndOfMonth()).stream().filter(d -> d.kind() == kind).flatMap(Taxed::of); }

    private ReportDataset sales(YearMonth month) {
        var rows = taxed(month, Kind.Sale).toList();
        var control = new HashMap<String, String>();
        store.list(EtimsDocument.class, "select e from EtimsDocument e where e.documentNumber in ?1", rows.stream().map(r -> r.document().number()).toList())
            .forEach(e -> control.put(e.getDocumentNumber(), e.getControlNumber()));
        return withSums(ReportDataset.of(rows.stream().map(r -> row(r.document().partyPin(), r.document().partyName(), control.get(r.document().number()), r.document().date(), r.document().number(),
            r.document().description(), r.code(), r.net(), r.tax()))));
    }

    private ReportDataset purchases(YearMonth month) {
        return withSums(ReportDataset.of(taxed(month, Kind.Purchase).filter(r -> r.tax().signum() != 0).map(r -> row(r.document().partyPin(), r.document().partyName(), r.document().date(),
            r.document().partyInvoiceNumber(), r.document().number(), r.document().description(), r.code(), r.net(), r.tax()))));
    }
}
