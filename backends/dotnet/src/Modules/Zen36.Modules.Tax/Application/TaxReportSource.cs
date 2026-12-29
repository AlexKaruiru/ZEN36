using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Tax.Application;

/// <summary>VAT schedules shaped like the iTax VAT return sections (export as CSV from rpt), withholding certificates and the filing calendar.</summary>
public sealed class TaxReportSource(ITaxRegister register, ITaxRepository store, ITaxComplianceService tax) : IReportSource
{
    public const string Permission = "tax.view";

    private static readonly ReportParameter Year = new("year", "Year", ReportParameterType.Number, Required: true);

    private static readonly ReportParameter Month = new("month", "Month", ReportParameterType.Number, Required: true);

    private static ReportColumn Money(string key, string label) => new(key, label, ReportColumnType.Money);

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("tax.vat_sales", "VAT sales schedule", "tax", Permission, "Posted sales of a month with VAT: customer PIN, eTIMS control number, invoice, taxable value and VAT.",
            [Year, Month],
            [new("pin", "PIN of purchaser"), new("name", "Name of purchaser"), new("controlNumber", "eTIMS / CU invoice no"), new("date", "Invoice date", ReportColumnType.Date),
                new("invoice", "Invoice no"), new("description", "Description"), new("taxCode", "Tax code"), Money("taxable", "Taxable value"), Money("vat", "Amount of VAT")]),
        new("tax.vat_purchases", "VAT purchases schedule", "tax", Permission, "Posted purchases of a month with input VAT: supplier PIN, supplier invoice, taxable value and VAT.",
            [Year, Month],
            [new("pin", "PIN of supplier"), new("name", "Name of supplier"), new("date", "Invoice date", ReportColumnType.Date), new("invoice", "Supplier invoice no"),
                new("number", "Our bill no"), new("description", "Description"), new("taxCode", "Tax code"), Money("taxable", "Taxable value"), Money("vat", "Amount of VAT")]),
        new("tax.withholding", "Withholding certificates", "tax", Permission, "Withholding income tax and VAT certificates of a month, received and issued.",
            [Year, Month],
            [new("direction", "Direction"), new("kind", "Kind"), new("certificate", "Certificate no"), new("date", "Date", ReportColumnType.Date), new("pin", "PIN"),
                new("name", "Name"), new("invoice", "Invoice no"), Money("gross", "Gross"), Money("withheld", "Tax withheld")]),
        new("tax.calendar", "Tax filing calendar", "tax", Permission, "Every obligation per month of a year: due date and status (Filed, Paid, Due, Overdue, Upcoming).",
            [Year],
            [new("period", "Period"), new("obligation", "Obligation"), new("due", "Due", ReportColumnType.Date), new("status", "Status"), Money("payable", "Payable"),
                new("acknowledgement", "Acknowledgement")]),
    ];

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        var year = (int)args.Number("year")!.Value;
        if (code == "tax.calendar")
        {
            return new ReportDataset([.. (await tax.CalendarAsync(year, cancellationToken))
                .Select(c => (IReadOnlyList<object?>)[c.Period, c.ObligationCode, c.DueDate, c.Status, c.Payable, c.AcknowledgementNo])]);
        }

        var month = (int)args.Number("month")!.Value;
        if (month is < 1 or > 12)
        {
            return TaxErrors.Invalid("Month: 1-12.");
        }

        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);
        if (code == "tax.withholding")
        {
            var certs = (await tax.ListCertificatesAsync(year, month, null, cancellationToken)).Where(c => c.VoidedAt is null).ToList();
            return new ReportDataset([.. certs.Select(c => (IReadOnlyList<object?>)[c.Direction.ToString(), c.Kind.ToString(), c.CertificateNo, c.Date, c.PartyPin, c.PartyName,
                c.InvoiceNumber, c.GrossAmount, c.TaxWithheld])], [null, null, null, null, null, null, null, certs.Sum(c => c.GrossAmount), certs.Sum(c => c.TaxWithheld)]);
        }

        var sale = code == "tax.vat_sales";
        var documents = (await register.ListAsync(from, to, cancellationToken)).Where(d => d.Kind == (sale ? TaxDocumentKind.Sale : TaxDocumentKind.Purchase)).ToList();
        var numbers = documents.Select(d => d.Number).ToList();
        var control = sale
            ? (await store.ListAsync<EtimsDocument>(e => numbers.Contains(e.DocumentNumber), cancellationToken)).ToDictionary(e => e.DocumentNumber, e => e.ControlNumber)
            : [];
        var rows = documents.SelectMany(d => d.Lines.Where(l => l.TaxCode is not null).GroupBy(l => l.TaxCode).Select(g => (Doc: d, TaxCode: g.Key!, Net: g.Sum(l => l.Net), Tax: g.Sum(l => l.Tax))))
            .Where(r => sale || r.Tax != 0).ToList();
        IReadOnlyList<object?> Row((TaxDocument Doc, string TaxCode, decimal Net, decimal Tax) r) => sale
            ? [r.Doc.PartyPin, r.Doc.PartyName, control.GetValueOrDefault(r.Doc.Number), r.Doc.Date, r.Doc.Number, r.Doc.Description, r.TaxCode, r.Net, r.Tax]
            : [r.Doc.PartyPin, r.Doc.PartyName, r.Doc.Date, r.Doc.PartyInvoiceNumber, r.Doc.Number, r.Doc.Description, r.TaxCode, r.Net, r.Tax];
        return new ReportDataset([.. rows.Select(Row)], [null, null, null, null, null, null, null, rows.Sum(r => r.Net), rows.Sum(r => r.Tax)]);
    }
}
