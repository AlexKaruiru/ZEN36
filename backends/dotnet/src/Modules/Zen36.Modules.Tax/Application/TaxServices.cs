using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Payroll;

namespace Zen36.Modules.Tax.Application;

public sealed class TaxComplianceService(ITaxRepository store, ITaxUnitOfWork unitOfWork, ITaxRegister register, ICurrentUser currentUser, IClock clock, IOptions<TaxOptions> options,
    IEnumerable<IPayrollTaxSource> payroll)
    : ITaxComplianceService
{
    private static readonly (string Code, string Name, ObligationKind Kind, int DueDay)[] KenyaDefaults =
    [
        ("VAT", "Value added tax", ObligationKind.Vat, 20),
        ("PAYE", "Pay as you earn", ObligationKind.Manual, 9),
        ("NSSF", "NSSF contributions", ObligationKind.Manual, 9),
        ("SHIF", "Social health insurance", ObligationKind.Manual, 9),
        ("AHL", "Affordable housing levy", ObligationKind.Manual, 9),
        ("NITA", "Industrial training levy", ObligationKind.Manual, 9),
        ("WHT", "Withholding income tax", ObligationKind.WithholdingTax, 5),
        ("WHVAT", "Withholding VAT", ObligationKind.WithholdingVat, 5),
        ("TOT", "Turnover tax", ObligationKind.Manual, 20),
    ];

    public async Task<IReadOnlyList<ObligationDto>> ListObligationsAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListAsync<TaxObligation>(null, cancellationToken)).OrderBy(o => o.Code).Select(Dto)];

    public async Task<Result<ObligationDto>> CreateObligationAsync(CreateObligationRequest request, CancellationToken cancellationToken)
    {
        var created = TaxObligation.Create(request.Code, request.Name, request.Kind, request.DueDay, request.StartsOn);
        if (created.IsFailure)
        {
            return created.Error;
        }

        store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? Dto(created.Value) : TaxErrors.Exists("Obligation", created.Value.Code);
    }

    public async Task<Result<ObligationDto>> UpdateObligationAsync(string code, UpdateObligationRequest request, CancellationToken cancellationToken)
    {
        if (await ObligationAsync(code, cancellationToken) is not { } obligation)
        {
            return TaxErrors.NotFound("Obligation", code);
        }

        var updated = obligation.Update(request.Name, request.DueDay, request.IsActive, request.StartsOn);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(obligation);
    }

    public async Task<IReadOnlyList<ObligationDto>> AddKenyaDefaultsAsync(DateOnly? startsOn, CancellationToken cancellationToken)
    {
        var existing = (await store.ListAsync<TaxObligation>(null, cancellationToken)).Select(o => o.Code).ToHashSet();
        foreach (var d in KenyaDefaults.Where(d => !existing.Contains(d.Code)))
        {
            store.Add(TaxObligation.Create(d.Code, d.Name, d.Kind, d.DueDay, startsOn).Value);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ListObligationsAsync(cancellationToken);
    }

    /// <summary>Every active obligation for each month of the year it is filed for, and months that have a return anyway: Filed / Paid, Overdue (past due, not filed), Due (month ended, not yet due) or Upcoming.</summary>
    public async Task<IReadOnlyList<CalendarEntryDto>> CalendarAsync(int year, CancellationToken cancellationToken)
    {
        year = year == 0 ? clock.Today.Year : year; // 0 = this year
        var obligations = (await store.ListAsync<TaxObligation>(null, cancellationToken)).OrderBy(o => o.Code).ToList();
        var returns = (await store.ListAsync<TaxReturn>(r => r.Year == year, cancellationToken)).ToDictionary(r => (r.ObligationCode, r.Month));
        var today = clock.Today;
        var result = new List<CalendarEntryDto>();
        foreach (var month in Enumerable.Range(1, 12))
        {
            foreach (var o in obligations)
            {
                var due = o.DueDate(year, month);
                if (!returns.TryGetValue((o.Code, month), out var r) && !(o.IsActive && o.Covers(year, month)))
                {
                    continue;
                }

                var status = r?.Status switch
                {
                    ReturnStatus.Filed => "Filed",
                    ReturnStatus.Paid => "Paid",
                    _ when today > due => "Overdue",
                    _ when today >= new DateOnly(year, month, 1).AddMonths(1) => "Due",
                    _ => "Upcoming",
                };
                result.Add(new(o.Code, o.Name, $"{year:0000}-{month:00}", due, status, r?.Payable, r?.AcknowledgementNo));
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<TaxReturnDto>> ListReturnsAsync(int year, CancellationToken cancellationToken)
    {
        var obligations = (await store.ListAsync<TaxObligation>(null, cancellationToken)).ToDictionary(o => o.Code);
        return [.. (await store.ListAsync<TaxReturn>(r => r.Year == year, cancellationToken))
            .OrderByDescending(r => r.Month).ThenBy(r => r.ObligationCode).Select(r => Dto(r, obligations[r.ObligationCode], [], false))];
    }

    public async Task<Result<IReadOnlyList<ReturnDocumentDto>>> ListReturnDocumentsAsync(string obligationCode, int year, int month, CancellationToken cancellationToken)
    {
        if (await FindAsync(obligationCode, year, month, cancellationToken) is not { } found)
        {
            return NoReturn(obligationCode, year, month);
        }

        if (found.Obligation.Kind != ObligationKind.Vat)
        {
            return Result<IReadOnlyList<ReturnDocumentDto>>.Success([]);
        }

        var (from, to) = MonthOf(year, month);
        return Result<IReadOnlyList<ReturnDocumentDto>>.Success([.. (await register.ListAsync(from, to, cancellationToken))
            .SelectMany(d => d.Lines.Where(l => l.TaxCode is not null).GroupBy(l => (l.TaxCode, l.TaxRate))
                .Select(g => new ReturnDocumentDto(d.Kind, d.Number, d.PartyInvoiceNumber, d.Date, d.PartyName, d.PartyPin, g.Key.TaxCode!, g.Key.TaxRate, g.Sum(l => l.Net), g.Sum(l => l.Tax))))]);
    }

    /// <summary>
    /// Works the return out (again, while Draft). VAT: posted sales and purchases of the month from the ledger, withholding VAT
    /// certificates received in the month, and the previous month's filed credit carried forward.
    /// </summary>
    public async Task<Result<TaxReturnDto>> PrepareAsync(PrepareReturnRequest request, CancellationToken cancellationToken)
    {
        if (await ObligationAsync(request.ObligationCode, cancellationToken) is not { } obligation)
        {
            return TaxErrors.NotFound("Obligation", request.ObligationCode);
        }

        if (request.Year is < 2000 or > 2100 || request.Month is < 1 or > 12)
        {
            return TaxErrors.Invalid("Period: a year and a month 1-12.");
        }

        if (clock.Today <= MonthOf(request.Year, request.Month).To)
        {
            return TaxErrors.PeriodOpen($"{request.Year:0000}-{request.Month:00}");
        }

        if (!obligation.Covers(request.Year, request.Month))
        {
            return TaxErrors.Invalid($"{obligation.Code} is filed from {obligation.StartsOn:yyyy-MM}.");
        }

        VatFigures figures;
        IReadOnlyList<string> warnings = [];
        if (obligation.Kind != ObligationKind.Manual)
        {
            (figures, warnings) = await ComputeAsync(obligation, request.Year, request.Month, cancellationToken);
        }
        else if ((request.Amount ?? await PayrollOwesAsync(obligation, request.Year, request.Month, cancellationToken)) is { } amount && TaxErrors.Money(amount))
        {
            figures = VatFigures.Amount(amount);
        }
        else
        {
            return TaxErrors.Invalid($"{obligation.Code} is entered by hand: give the amount (0 or more, 2 decimals).");
        }

        var period = await ReturnAsync(obligation.Code, request.Year, request.Month, cancellationToken);
        if (period is null)
        {
            store.Add(period = new TaxReturn(obligation.Code, request.Year, request.Month));
        }

        var set = period.SetFigures(figures);
        if (set.IsFailure)
        {
            return set.Error;
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? Dto(period, obligation, warnings, false) : TaxErrors.Exists("Return", $"{obligation.Code} {period.Period}");
    }

    private async Task<decimal?> PayrollOwesAsync(TaxObligation obligation, int year, int month, CancellationToken ct)
    {
        foreach (var source in obligation.Kind == ObligationKind.Manual ? payroll : [])
        {
            if (await source.OwedAsync(obligation.Code, year, month, ct) is { } owed)
            {
                return owed;
            }
        }

        return null;
    }

    public async Task<Result<PayrollAmountDto>> PayrollAmountAsync(string obligationCode, int year, int month, CancellationToken cancellationToken)
    {
        if (await ObligationAsync(obligationCode, cancellationToken) is not { } obligation)
        {
            return TaxErrors.NotFound("Obligation", obligationCode);
        }

        return year is < 2000 or > 2100 || month is < 1 or > 12
            ? TaxErrors.Invalid("Period: a year and a month 1-12.")
            : new PayrollAmountDto(await PayrollOwesAsync(obligation, year, month, cancellationToken));
    }

    public async Task<Result<TaxReturnDto>> GetReturnAsync(string obligationCode, int year, int month, CancellationToken cancellationToken) =>
        await FindAsync(obligationCode, year, month, cancellationToken) is { } found ? await ReadAsync(found.Return, found.Obligation, cancellationToken) : NoReturn(obligationCode, year, month);

    public async Task<Result<TaxReturnDto>> FileAsync(string obligationCode, int year, int month, FileReturnRequest request, CancellationToken cancellationToken)
    {
        if (await FindAsync(obligationCode, year, month, cancellationToken) is not var (r, obligation))
        {
            return NoReturn(obligationCode, year, month);
        }

        // What was sent to the tax authority must be what the books say now.
        if (r.Status == ReturnStatus.Draft && (await ReadAsync(r, obligation, cancellationToken)).Changed)
        {
            return TaxErrors.FiguresChanged(r.ObligationCode, r.Period);
        }

        var filed = r.File(request.AcknowledgementNo, currentUser.UserName ?? string.Empty, clock.UtcNow);
        if (filed.IsFailure)
        {
            return filed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(r, obligation, [], false);
    }

    public async Task<Result<TaxReturnDto>> PayAsync(string obligationCode, int year, int month, PayReturnRequest request, CancellationToken cancellationToken)
    {
        if (await FindAsync(obligationCode, year, month, cancellationToken) is not var (r, obligation))
        {
            return NoReturn(obligationCode, year, month);
        }

        if (request.PaidOn > clock.Today)
        {
            return TaxErrors.Invalid("The payment date cannot be in the future.");
        }

        var paid = r.Pay(request.PaymentReference, request.PaidOn);
        if (paid.IsFailure)
        {
            return paid.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ReadAsync(r, obligation, cancellationToken);
    }

    public async Task<Result<CertificateDto>> AddCertificateAsync(CreateCertificateRequest request, CancellationToken cancellationToken)
    {
        if (request.Date > clock.Today)
        {
            return TaxErrors.Invalid("A certificate cannot be dated in the future.");
        }

        var created = WithholdingCertificate.Create(request.Direction, request.Kind, request.CertificateNo, request.Date, request.PartyPin, request.PartyName,
            request.InvoiceNumber, request.GrossAmount, request.TaxWithheld);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var c = created.Value;
        if (await FiledWithAsync(c, cancellationToken) is { } filed)
        {
            return TaxErrors.ReturnFiled(filed.ObligationCode, filed.Period);
        }

        store.Add(c);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? Dto(c) : TaxErrors.Exists("Certificate", c.CertificateNo);
    }

    public async Task<Result<CertificateDto>> VoidCertificateAsync(Guid id, VoidCertificateRequest request, CancellationToken cancellationToken)
    {
        if ((await store.ListAsync<WithholdingCertificate>(x => x.Id == id, cancellationToken)).FirstOrDefault() is not { } c)
        {
            return TaxErrors.NotFound("Certificate", id.ToString());
        }

        if (await FiledWithAsync(c, cancellationToken) is { } filed)
        {
            return TaxErrors.ReturnFiled(filed.ObligationCode, filed.Period);
        }

        var voided = c.Void(request.Reason, currentUser.UserName ?? string.Empty, clock.UtcNow);
        if (voided.IsFailure)
        {
            return voided.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(c);
    }

    public async Task<IReadOnlyList<CertificateDto>> ListCertificatesAsync(int year, int? month, CertificateDirection? direction, CancellationToken cancellationToken)
    {
        var from = new DateOnly(year, month ?? 1, 1);
        var to = from.AddMonths(month is null ? 12 : 1).AddDays(-1);
        return [.. (await store.ListAsync<WithholdingCertificate>(c => c.Date >= from && c.Date <= to && (direction == null || c.Direction == direction), cancellationToken))
            .OrderBy(c => c.Date).ThenBy(c => c.CertificateNo).Select(Dto)];
    }

    internal static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    private static (DateOnly From, DateOnly To) MonthOf(int year, int month) => (new(year, month, 1), new DateOnly(year, month, 1).AddMonths(1).AddDays(-1));

    private static Error NoReturn(string code, int year, int month) => TaxErrors.NotFound("Return", $"{Norm(code)} {year:0000}-{month:00}");

    /// <summary>The figures as the ledger and the certificates give them now.</summary>
    private async Task<(VatFigures Figures, IReadOnlyList<string> Warnings)> ComputeAsync(TaxObligation obligation, int year, int month, CancellationToken ct)
    {
        var (from, to) = MonthOf(year, month);
        if (obligation.Kind != ObligationKind.Vat)
        {
            var kind = obligation.Kind == ObligationKind.WithholdingTax ? WithholdingKind.IncomeTax : WithholdingKind.Vat;
            return (VatFigures.Amount((await Certificates(from, to, CertificateDirection.Issued, kind, ct)).Sum(c => c.TaxWithheld)), []);
        }

        var warnings = new List<string>();
        var documents = await register.ListAsync(from, to, ct);
        var credits = (await Certificates(from, to, CertificateDirection.Received, WithholdingKind.Vat, ct)).Sum(c => c.TaxWithheld);
        var before = from.AddMonths(-1);
        var previous = await ReturnAsync(obligation.Code, before.Year, before.Month, ct);
        decimal broughtForward = 0;
        if (previous is { Status: not ReturnStatus.Draft })
        {
            broughtForward = previous.CreditCarriedForward;
        }
        else if (previous is not null || (obligation.StartsOn is not null && obligation.Covers(before.Year, before.Month)))
        {
            warnings.Add($"The {before:yyyy-MM} return is not filed: its credit is not brought forward.");
        }

        var figures = VatCalculator.Compute(documents.SelectMany(d => d.Lines.Select(l => new VatCalculator.Line(d.Kind == TaxDocumentKind.Sale, l.TaxCode, l.TaxRate, l.Net, l.Tax))),
            options.Value.ExemptTaxCodes.Select(c => c.ToUpperInvariant()).ToHashSet(), credits, broughtForward);
        var noPin = documents.Where(d => d.Kind == TaxDocumentKind.Purchase && d.Tax != 0 && string.IsNullOrWhiteSpace(d.PartyPin)).Select(d => d.Number).ToList();
        if (noPin.Count > 0)
        {
            warnings.Add($"Purchases with input VAT but no supplier PIN (needed in the purchases schedule): {string.Join(", ", noPin.Take(20))}.");
        }

        return (figures, warnings);
    }

    /// <summary>With what is wrong with a draft now, and whether the books have moved on since it was prepared or filed.</summary>
    private async Task<TaxReturnDto> ReadAsync(TaxReturn r, TaxObligation obligation, CancellationToken ct)
    {
        if (obligation.Kind == ObligationKind.Manual)
        {
            return Dto(r, obligation, [], false);
        }

        var (figures, warnings) = await ComputeAsync(obligation, r.Year, r.Month, ct);
        return Dto(r, obligation, r.Status == ReturnStatus.Draft ? warnings : [], figures != r.Figures);
    }

    private async Task<(TaxReturn Return, TaxObligation Obligation)?> FindAsync(string? code, int year, int month, CancellationToken ct) =>
        await ReturnAsync(code, year, month, ct) is { } r && await ObligationAsync(code, ct) is { } o ? (r, o) : null;

    /// <summary>The filed return this certificate counts (or would count) in, if any.</summary>
    private async Task<TaxReturn?> FiledWithAsync(WithholdingCertificate c, CancellationToken ct)
    {
        ObligationKind? usedBy = (c.Direction, c.Kind) switch
        {
            (CertificateDirection.Received, WithholdingKind.Vat) => ObligationKind.Vat,
            (CertificateDirection.Issued, WithholdingKind.Vat) => ObligationKind.WithholdingVat,
            (CertificateDirection.Issued, _) => ObligationKind.WithholdingTax,
            _ => null, // income tax withheld from us: a credit for the annual return
        };
        var codes = (await store.ListAsync<TaxObligation>(o => o.Kind == usedBy, ct)).Select(o => o.Code).ToList();
        return (await store.ListAsync<TaxReturn>(r => codes.Contains(r.ObligationCode) && r.Year == c.Date.Year && r.Month == c.Date.Month && r.Status != ReturnStatus.Draft, ct)).FirstOrDefault();
    }

    private async Task<List<WithholdingCertificate>> Certificates(DateOnly from, DateOnly to, CertificateDirection direction, WithholdingKind kind, CancellationToken ct) =>
        await store.ListAsync<WithholdingCertificate>(c => c.Date >= from && c.Date <= to && c.Direction == direction && c.Kind == kind && c.VoidedAt == null, ct);

    private async Task<TaxObligation?> ObligationAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<TaxObligation>(o => o.Code == Norm(code), ct)).FirstOrDefault();

    private async Task<TaxReturn?> ReturnAsync(string? code, int year, int month, CancellationToken ct) =>
        (await store.ListAsync<TaxReturn>(r => r.ObligationCode == Norm(code) && r.Year == year && r.Month == month, ct)).FirstOrDefault();

    private static ObligationDto Dto(TaxObligation o) => new(o.Code, o.Name, o.Kind, o.DueDay, o.IsActive, o.StartsOn);

    private static CertificateDto Dto(WithholdingCertificate c) =>
        new(c.Id, c.Direction, c.Kind, c.CertificateNo, c.Date, c.PartyPin, c.PartyName, c.InvoiceNumber, c.GrossAmount, c.TaxWithheld, c.VoidedBy, c.VoidedAt, c.VoidReason);

    private static TaxReturnDto Dto(TaxReturn r, TaxObligation o, IReadOnlyList<string> warnings, bool changed) =>
        new(r.ObligationCode, o.Name, o.Kind, o.DueDate(r.Year, r.Month), changed, r.Period, r.Status, r.TaxableSales, r.ZeroRatedSales, r.ExemptSales, r.OutputTax, r.TaxablePurchases, r.InputTax, r.WithholdingCredits,
            r.CreditBroughtForward, r.Payable, r.CreditCarriedForward, r.AcknowledgementNo, r.FiledAt, r.FiledBy, r.PaymentReference, r.PaidOn, warnings);
}

public sealed class EtimsService(ITaxRepository store, ITaxUnitOfWork unitOfWork, ITaxRegister register, IEtimsGateway gateway, IClock clock, IOptions<TaxOptions> options)
    : IEtimsService
{
    public EtimsSetupDto Setup() => new(gateway.Enabled, gateway.Simulated, string.IsNullOrWhiteSpace(options.Value.Pin) ? null : options.Value.Pin, options.Value.Etims.MaxAttempts);

    public async Task<EtimsRetryResultDto> RetryAsync(CancellationToken cancellationToken)
    {
        var max = options.Value.Etims.MaxAttempts;
        var stuck = await store.ListAsync<EtimsDocument>(e => e.Status == EtimsStatus.Failed && e.Attempts >= max, cancellationToken);
        stuck.ForEach(e => e.Retry());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new(stuck.Count);
    }

    public async Task<Result<EtimsQueueResultDto>> QueueAsync(QueueEtimsRequest request, CancellationToken cancellationToken)
    {
        if (request.To < request.From || request.To.DayNumber - request.From.DayNumber > 366)
        {
            return TaxErrors.Invalid("Queue: from on or before to, at most a year.");
        }

        // Credit notes go to eTIMS as another kind of receipt: not built yet.
        var sales = (await register.ListAsync(request.From, request.To, cancellationToken)).Where(d => d.Kind == TaxDocumentKind.Sale && !d.IsNote).ToList();
        var numbers = sales.Select(s => s.Number).ToList();
        var queued = (await store.ListAsync<EtimsDocument>(e => numbers.Contains(e.DocumentNumber), cancellationToken)).Select(e => e.DocumentNumber).ToHashSet();
        var added = 0;
        foreach (var s in sales.Where(s => !queued.Contains(s.Number)))
        {
            store.Add(new EtimsDocument(s.Number, s.Date, s.PartyName, s.PartyPin, s.Net, s.Tax));
            added++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new EtimsQueueResultDto(added, queued.Count);
    }

    public async Task<Result<EtimsSendResultDto>> SendAsync(CancellationToken cancellationToken)
    {
        if (!gateway.Enabled)
        {
            return TaxErrors.EtimsOff;
        }

        var max = options.Value.Etims.MaxAttempts;
        var due = (await store.ListAsync<EtimsDocument>(e => e.Status != EtimsStatus.Sent && e.Attempts < max, cancellationToken))
            .OrderBy(e => e.Date).ThenBy(e => e.DocumentNumber).Take(200).ToList();
        int sent = 0, failed = 0;
        var errors = new List<string>();
        foreach (var group in due.GroupBy(d => d.Date))
        {
            var source = (await register.ListAsync(group.Key, group.Key, cancellationToken)).Where(d => d.Kind == TaxDocumentKind.Sale).ToDictionary(d => d.Number);
            foreach (var doc in group)
            {
                if (!source.TryGetValue(doc.DocumentNumber, out var invoice))
                {
                    doc.Failed("The invoice is no longer posted in the ledger.");
                }
                else
                {
                    var result = await gateway.SendAsync(new(options.Value.Pin, invoice.Number, invoice.Date, invoice.PartyName, invoice.PartyPin,
                        [.. invoice.Lines.Select(l => new EtimsInvoiceLine(l.Description, l.TaxCode, l.TaxRate, l.Net, l.Tax))]), cancellationToken);
                    if (result.IsSuccess)
                    {
                        doc.Sent(result.Value.ControlNumber, result.Value.Signature, clock.UtcNow);
                    }
                    else
                    {
                        doc.Failed(result.Error.Message);
                    }
                }

                if (doc.Status == EtimsStatus.Sent)
                {
                    sent++;
                }
                else
                {
                    failed++;
                    errors.Add($"{doc.DocumentNumber}: {doc.LastError}");
                }

                await unitOfWork.SaveChangesAsync(cancellationToken); // per document: a crash keeps what was sent
            }
        }

        return new EtimsSendResultDto(sent, failed, errors);
    }

    public async Task<IReadOnlyList<EtimsDocumentDto>> ListAsync(EtimsStatus? status, DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        [.. (await store.ListAsync<EtimsDocument>(e => (status == null || e.Status == status) && (from == null || e.Date >= from) && (to == null || e.Date <= to), cancellationToken))
            .OrderBy(e => e.Date).ThenBy(e => e.DocumentNumber)
            .Select(e => new EtimsDocumentDto(e.DocumentNumber, e.Date, e.CustomerName, e.CustomerPin, e.Net, e.Tax, e.Status, e.Attempts, e.LastError, e.ControlNumber, e.SentAt))];
}
