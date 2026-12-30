using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class ArInvoiceService(
    IArInvoiceRepository invoices,
    ICustomerRepository customers,
    ICurrencyRepository currencies,
    ITaxCodeRepository taxCodes,
    IAccountRepository accounts,
    IDocumentNumbers numbers,
    IExchangeRateService exchange,
    IPostingService posting,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IValidator<CreateInvoiceRequest> validator) : IArInvoiceService, IReceivablesService
{
    public async Task<IReadOnlyList<InvoiceDto>> ListAsync(string? customerCode, bool openOnly, CancellationToken cancellationToken) =>
        (await invoices.ListAsync(customerCode?.Trim().ToUpperInvariant(), openOnly, cancellationToken)).Select(i => i.ToDto()).ToList();

    public async Task<Result<InvoiceDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await invoices.GetAsync(id, false, cancellationToken) is { } i ? i.ToDto() : LedgerErrors.InvoiceNotFound(id);

    public Task<Result<InvoiceDto>> CreateAsync(CreateInvoiceRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request, cancellationToken);

    public Task<Result<InvoiceDto>> CorrectAsync(Guid id, CreateInvoiceRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request, cancellationToken);

    /// <summary>A new one, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<InvoiceDto>> SaveAsync(Guid? correctId, CreateInvoiceRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var lines = request.Lines.Select(l => new ArInvoiceLineInput(l.Description, l.IncomeAccountCode, l.Quantity, l.UnitPrice, l.TaxCode)).ToList();
        var created = await CreateCoreAsync(request.CustomerCode, request.InvoiceDate, request.Reference, request.Description, lines, null, correctId, cancellationToken);
        return created.IsFailure ? created.Error : created.Value.ToDto();
    }

    public async Task<CustomerInfo?> GetCustomerAsync(string customerCode, CancellationToken cancellationToken)
    {
        var customer = await customers.GetAsync((customerCode ?? string.Empty).Trim().ToUpperInvariant(), false, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var currency = await currencies.GetAsync(customer.CurrencyCode, false, cancellationToken);
        return new CustomerInfo(customer.Code, customer.Name, customer.CurrencyCode, currency?.IsBase == true, customer.IsActive);
    }

    public async Task<CustomerCredit?> GetCreditAsync(string customerCode, CancellationToken cancellationToken)
    {
        if (await customers.GetAsync((customerCode ?? string.Empty).Trim().ToUpperInvariant(), false, cancellationToken) is not { } customer)
        {
            return null;
        }

        var late = (await invoices.ListAsync(customer.Code, openOnly: true, cancellationToken)).Where(i => i.DueDate < clock.Today).ToList();
        return new CustomerCredit(
            customer.CreditLimit, await invoices.ExposureAsync(customer.Id, null, cancellationToken), late.Sum(i => i.Outstanding), late.Count == 0 ? null : late.Min(i => i.DueDate));
    }

    public async Task<ExistingArInvoice?> FindInvoiceAsync(string customerCode, string reference, CancellationToken cancellationToken)
    {
        var customer = await customers.GetAsync((customerCode ?? string.Empty).Trim().ToUpperInvariant(), false, cancellationToken);
        var invoice = customer is null || string.IsNullOrWhiteSpace(reference) ? null : await invoices.FindByReferenceAsync(customer.Id, reference.Trim(), cancellationToken);
        return invoice is null ? null : new ExistingArInvoice(invoice.Id, invoice.Number, invoice.GrossTotal, invoice.IsPosted, invoice.Status == ApprovalStatus.Rejected);
    }

    public async Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken)
    {
        var created = await CreateCoreAsync(command.CustomerCode, command.InvoiceDate, command.Reference, command.Description, command.Lines, command.SourceModule, null, cancellationToken, command.CreditChecked);
        return created.IsFailure
            ? created.Error
            : new ArInvoiceCreated(created.Value.Id, created.Value.Number, created.Value.GrossTotal, created.Value.IsPosted);
    }

    public Task<Result<InvoiceDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<InvoiceDto>(async ct =>
        {
            await unitOfWork.LockAsync<ArInvoice>(id, ct);
            var invoice = await invoices.GetAsync(id, true, ct);
            if (invoice is null)
            {
                return LedgerErrors.InvoiceNotFound(id);
            }

            var approved = invoice.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (approved.IsFailure)
            {
                return approved.Error;
            }

            var posted = await PostAsync(invoice, ct);
            return posted.IsFailure ? posted.Error : invoice.ToDto();
        }, cancellationToken);

    public Task<Result<InvoiceDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<InvoiceDto>(async ct =>
        {
            await unitOfWork.LockAsync<ArInvoice>(id, ct);
            var invoice = await invoices.GetAsync(id, true, ct);
            if (invoice is null)
            {
                return LedgerErrors.InvoiceNotFound(id);
            }

            var rejected = invoice.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsFailure)
            {
                return rejected.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return invoice.ToDto();
        }, cancellationToken);

    /// <summary>Unpaid posted invoices by how far past due they are on <paramref name="asOf"/> (default today), in each customer's currency.</summary>
    public async Task<IReadOnlyList<AgingRowDto>> AgingAsync(DateOnly? asOf, CancellationToken cancellationToken)
    {
        var day = asOf ?? clock.Today;
        var open = await invoices.ListAsync(null, openOnly: true, cancellationToken);
        var names = (await customers.ListAsync(cancellationToken)).ToDictionary(c => c.Code, c => c.Name);
        return open
            .Where(i => i.InvoiceDate <= day)
            .GroupBy(i => (i.CustomerCode, i.CurrencyCode))
            .Select(g =>
            {
                decimal Bucket(int from, int to) => g.Where(i => Overdue(i) >= from && Overdue(i) <= to).Sum(i => i.Outstanding);
                return new AgingRowDto(
                    g.Key.CustomerCode,
                    names.GetValueOrDefault(g.Key.CustomerCode, g.Key.CustomerCode),
                    g.Key.CurrencyCode,
                    Bucket(int.MinValue, 0),
                    Bucket(1, 30),
                    Bucket(31, 60),
                    Bucket(61, 90),
                    Bucket(91, int.MaxValue),
                    g.Sum(i => i.Outstanding));
            })
            .OrderBy(r => r.CustomerCode)
            .ToList();

        int Overdue(ArInvoice i) => day.DayNumber - i.DueDate.DayNumber;
    }

    private async Task<Result<ArInvoice>> CreateCoreAsync(
        string customerCode, DateOnly invoiceDate, string? reference, string description, IReadOnlyList<ArInvoiceLineInput> input,
        string? sourceModule, Guid? correctId, CancellationToken cancellationToken, bool creditChecked = false)
    {
        var code = (customerCode ?? string.Empty).Trim().ToUpperInvariant();
        var customer = await customers.GetAsync(code, false, cancellationToken);
        if (customer is null)
        {
            return LedgerErrors.CustomerNotFound(code);
        }

        var currency = await currencies.GetAsync(customer.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(customer.CurrencyCode);
        }

        var specs = new List<InvoiceLineSpec>();
        for (var i = 0; i < input.Count; i++)
        {
            var l = input[i];
            if (l.Quantity <= 0 || l.UnitPrice < 0)
            {
                return LedgerErrors.InvoiceLineInvalid(i + 1);
            }

            var net = currency.Round(l.Quantity * l.UnitPrice);
            var taxCode = string.IsNullOrWhiteSpace(l.TaxCode) ? null : l.TaxCode.Trim().ToUpperInvariant();
            var tax = 0m;
            if (taxCode is not null)
            {
                var code2 = await taxCodes.GetAsync(taxCode, false, cancellationToken);
                if (code2 is null)
                {
                    return LedgerErrors.TaxCodeNotFound(taxCode);
                }

                var split = code2.Calculate(net, inclusive: false, currency.DecimalPlaces);
                if (split.IsFailure)
                {
                    return split.Error;
                }

                tax = split.Value.Tax;
            }

            specs.Add(new InvoiceLineSpec(l.Description, l.IncomeAccountCode, l.Quantity, l.UnitPrice, taxCode, net, tax));
        }

        var codes = specs.Select(x => x.IncomeAccountCode.Trim()).Distinct().ToList();
        var known = (await accounts.GetByCodesAsync(codes, cancellationToken)).Select(a => a.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (codes.FirstOrDefault(c => !known.Contains(c)) is { } unknown)
        {
            return LedgerErrors.AccountNotFound(unknown);
        }

        if (!creditChecked && customer.CreditLimit is { } limit)
        {
            var wouldOwe = await invoices.ExposureAsync(customer.Id, correctId, cancellationToken) + specs.Sum(s => s.Net + s.Tax);
            if (wouldOwe > limit)
            {
                return LedgerErrors.CreditLimitExceeded(customer.Code, limit, wouldOwe);
            }
        }

        return await unitOfWork.InTransactionAsync<ArInvoice>(async ct =>
        {
            ArInvoice? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<ArInvoice>(id, ct);
                existing = await invoices.GetAsync(id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.InvoiceNotFound(id);
                }
            }

            var number = existing?.Number ?? $"INV-{await numbers.NextAsync("ar_invoice", ct):D6}";
            var created = ArInvoice.Create(number, customer, invoiceDate, reference, description, specs);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var invoice = existing ?? created.Value;
            if (existing is null)
            {
                if (sourceModule is not null)
                {
                    invoice.SetSource(sourceModule);
                }

                invoices.Add(invoice);
            }
            else
            {
                var corrected = existing.Correct(created.Value);
                if (corrected.IsFailure)
                {
                    return corrected.Error;
                }

                await unitOfWork.SaveChangesAsync(ct); // before it can be approved by policy: content changes only while it waits
            }

            invoice.ApplyApprovalPolicy(approvals, ArInvoice.RecordType, currentUser, clock.UtcNow);
            if (invoice.Status == ApprovalStatus.Approved)
            {
                var posted = await PostAsync(invoice, ct);
                return posted.IsFailure ? posted.Error : invoice;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return invoice;
        }, cancellationToken);
    }

    /// <summary>
    /// Dr customer's receivable, Cr each income account, Cr each tax code's output account, all in base currency at the
    /// invoice date's rate. Each credit is rounded on its own and the debit is their sum, so the journal always balances.
    /// </summary>
    private async Task<Result> PostAsync(ArInvoice invoice, CancellationToken ct)
    {
        var customer = await customers.GetAsync(invoice.CustomerCode, false, ct);
        var baseCurrency = await currencies.GetBaseAsync(ct);
        if (customer is null || baseCurrency is null)
        {
            return customer is null ? LedgerErrors.CustomerNotFound(invoice.CustomerCode) : LedgerErrors.BaseCurrencyMissing;
        }

        var conversion = await exchange.ConvertToBaseAsync(invoice.CurrencyCode, invoice.GrossTotal, invoice.InvoiceDate, ct);
        if (conversion.IsFailure)
        {
            return conversion.Error;
        }

        var rate = conversion.Value.Rate;
        var credits = new Dictionary<string, decimal>();
        void Credit(string account, decimal amount) => credits[account] = credits.GetValueOrDefault(account) + baseCurrency.Round(amount * rate);

        foreach (var line in invoice.Lines)
        {
            Credit(line.IncomeAccountCode, line.Net);
            if (line.Tax != 0 && line.TaxCode is not null)
            {
                var tax = await taxCodes.GetAsync(line.TaxCode, false, ct);
                if (tax?.OutputAccountCode is null)
                {
                    return LedgerErrors.TaxCodeNotFound(line.TaxCode);
                }

                Credit(tax.OutputAccountCode, line.Tax);
            }
        }

        var lines = new List<PostingLine> { new(customer.ReceivableAccountCode, credits.Values.Sum(), 0, $"{invoice.CustomerCode} {invoice.Number}") };
        lines.AddRange(credits.Where(c => c.Value != 0).Select(c => new PostingLine(c.Key, 0, c.Value)));

        var journal = await posting.PostAsync(
            new PostJournalCommand(invoice.InvoiceDate, invoice.Number, $"AR invoice {invoice.Number} {invoice.CustomerCode}", lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = invoice.MarkPosted(journal.Value.JournalId, rate, conversion.Value.RateDate);
        if (marked.IsFailure)
        {
            return marked;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
