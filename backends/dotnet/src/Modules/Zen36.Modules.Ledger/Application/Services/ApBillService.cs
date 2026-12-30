using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject should also need a permission once roles exist.
// Not yet: withholding tax. See STATE.md.
public sealed class ApBillService(
    IApBillRepository bills,
    ISupplierRepository suppliers,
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
    IOptionsMonitor<LedgerOptions> options,
    IValidator<CreateBillRequest> validator) : IApBillService, IPayablesService
{
    public async Task<IReadOnlyList<BillDto>> ListAsync(string? supplierCode, bool openOnly, CancellationToken cancellationToken) =>
        (await bills.ListAsync(supplierCode?.Trim().ToUpperInvariant(), openOnly, cancellationToken)).Select(i => i.ToDto()).ToList();

    public async Task<Result<BillDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await bills.GetAsync(id, false, cancellationToken) is { } i ? i.ToDto() : LedgerErrors.BillNotFound(id);

    public Task<Result<BillDto>> CreateAsync(CreateBillRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request, cancellationToken);

    public Task<Result<BillDto>> CorrectAsync(Guid id, CreateBillRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request, cancellationToken);

    /// <summary>A new one, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<BillDto>> SaveAsync(Guid? correctId, CreateBillRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var lines = request.Lines.Select(l => new ApBillLineInput(l.Description, l.ExpenseAccountCode, l.Quantity, l.UnitPrice, l.TaxCode)).ToList();
        var created = await CreateCoreAsync(request.SupplierCode, request.SupplierInvoiceNumber, request.BillDate, request.Reference, request.Description, lines, null, correctId, cancellationToken);
        return created.IsFailure ? created.Error : created.Value.ToDto();
    }

    public async Task<Result<ApBillCreated>> CreateBillAsync(CreateApBillCommand command, CancellationToken cancellationToken)
    {
        var created = await CreateCoreAsync(command.SupplierCode, command.SupplierInvoiceNumber, command.BillDate, command.Reference, command.Description, command.Lines, command.SourceModule, null, cancellationToken);
        return created.IsFailure
            ? created.Error
            : new ApBillCreated(created.Value.Id, created.Value.Number, created.Value.GrossTotal, created.Value.IsPosted);
    }

    public async Task<SupplierInfo?> GetSupplierAsync(string supplierCode, CancellationToken cancellationToken)
    {
        var supplier = await suppliers.GetAsync((supplierCode ?? string.Empty).Trim().ToUpperInvariant(), false, cancellationToken);
        if (supplier is null)
        {
            return null;
        }

        var currency = await currencies.GetAsync(supplier.CurrencyCode, false, cancellationToken);
        return new SupplierInfo(supplier.Code, supplier.Name, supplier.CurrencyCode, currency?.IsBase == true, supplier.IsActive);
    }

    public async Task<ExistingApBill?> FindBillAsync(string supplierCode, string supplierInvoiceNumber, CancellationToken cancellationToken)
    {
        var supplier = await suppliers.GetAsync((supplierCode ?? string.Empty).Trim().ToUpperInvariant(), false, cancellationToken);
        var bill = supplier is null ? null : await bills.FindBySupplierInvoiceAsync(supplier.Id, (supplierInvoiceNumber ?? string.Empty).Trim(), cancellationToken);
        return bill is null ? null : new ExistingApBill(bill.Id, bill.Number, bill.Reference, bill.GrossTotal, bill.IsPosted);
    }

    public Task<Result<BillDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<BillDto>(async ct =>
        {
            await unitOfWork.LockAsync<ApBill>(id, ct);
            var bill = await bills.GetAsync(id, true, ct);
            if (bill is null)
            {
                return LedgerErrors.BillNotFound(id);
            }

            var approved = bill.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (approved.IsFailure)
            {
                return approved.Error;
            }

            var posted = await PostAsync(bill, ct);
            return posted.IsFailure ? posted.Error : bill.ToDto();
        }, cancellationToken);

    public Task<Result<BillDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<BillDto>(async ct =>
        {
            await unitOfWork.LockAsync<ApBill>(id, ct);
            var bill = await bills.GetAsync(id, true, ct);
            if (bill is null)
            {
                return LedgerErrors.BillNotFound(id);
            }

            var rejected = bill.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsFailure)
            {
                return rejected.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return bill.ToDto();
        }, cancellationToken);

    /// <summary>Unpaid posted bills by how far past due they are on <paramref name="asOf"/> (default today), in each supplier's currency.</summary>
    public async Task<IReadOnlyList<ApAgingRowDto>> AgingAsync(DateOnly? asOf, CancellationToken cancellationToken)
    {
        var day = asOf ?? clock.Today;
        var open = await bills.ListAsync(null, openOnly: true, cancellationToken);
        var names = (await suppliers.ListAsync(cancellationToken)).ToDictionary(c => c.Code, c => c.Name);
        return open
            .Where(i => i.BillDate <= day)
            .GroupBy(i => (i.SupplierCode, i.CurrencyCode))
            .Select(g =>
            {
                decimal Bucket(int from, int to) => g.Where(i => Overdue(i) >= from && Overdue(i) <= to).Sum(i => i.Outstanding);
                return new ApAgingRowDto(
                    g.Key.SupplierCode,
                    names.GetValueOrDefault(g.Key.SupplierCode, g.Key.SupplierCode),
                    g.Key.CurrencyCode,
                    Bucket(int.MinValue, 0),
                    Bucket(1, 30),
                    Bucket(31, 60),
                    Bucket(61, 90),
                    Bucket(91, int.MaxValue),
                    g.Sum(i => i.Outstanding));
            })
            .OrderBy(r => r.SupplierCode)
            .ToList();

        int Overdue(ApBill i) => day.DayNumber - i.DueDate.DayNumber;
    }

    private async Task<Result<ApBill>> CreateCoreAsync(
        string supplierCode, string supplierInvoiceNumber, DateOnly billDate, string? reference, string description, IReadOnlyList<ApBillLineInput> input,
        string? sourceModule, Guid? correctId, CancellationToken cancellationToken)
    {
        var code = (supplierCode ?? string.Empty).Trim().ToUpperInvariant();
        var supplier = await suppliers.GetAsync(code, false, cancellationToken);
        if (supplier is null)
        {
            return LedgerErrors.SupplierNotFound(code);
        }

        var currency = await currencies.GetAsync(supplier.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(supplier.CurrencyCode);
        }

        supplierInvoiceNumber = supplierInvoiceNumber?.Trim() ?? string.Empty;
        if (supplierInvoiceNumber.Length > 0 && await bills.SupplierInvoiceExistsAsync(supplier.Id, supplierInvoiceNumber, correctId, cancellationToken))
        {
            return LedgerErrors.BillDuplicate(supplier.Code, supplierInvoiceNumber);
        }

        var specs = new List<BillLineSpec>();
        for (var i = 0; i < input.Count; i++)
        {
            var l = input[i];
            if (l.Quantity <= 0 || l.UnitPrice < 0)
            {
                return LedgerErrors.BillLineInvalid(i + 1);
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

            specs.Add(new BillLineSpec(l.Description, l.ExpenseAccountCode, l.Quantity, l.UnitPrice, taxCode, net, tax, currency.IsBase ? null : l.BaseNet));
        }

        var codes = specs.Select(x => x.ExpenseAccountCode.Trim()).Distinct().ToList();
        var known = (await accounts.GetByCodesAsync(codes, cancellationToken)).Select(a => a.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (codes.FirstOrDefault(c => !known.Contains(c)) is { } unknown)
        {
            return LedgerErrors.AccountNotFound(unknown);
        }

        return await unitOfWork.InTransactionAsync<ApBill>(async ct =>
        {
            ApBill? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<ApBill>(id, ct);
                existing = await bills.GetAsync(id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.BillNotFound(id);
                }
            }

            var number = existing?.Number ?? $"BILL-{await numbers.NextAsync("ap_bill", ct):D6}";
            var created = ApBill.Create(number, supplier, supplierInvoiceNumber, billDate, reference, description, specs);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var bill = existing ?? created.Value;
            if (existing is null)
            {
                if (sourceModule is not null)
                {
                    bill.SetSource(sourceModule);
                }

                bills.Add(bill);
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

            bill.ApplyApprovalPolicy(approvals, ApBill.RecordType, currentUser, clock.UtcNow);
            if (bill.Status == ApprovalStatus.Approved)
            {
                var posted = await PostAsync(bill, ct);
                return posted.IsFailure ? posted.Error : bill;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return bill;
        }, cancellationToken);
    }

    /// <summary>
    /// Dr each expense account, Dr each tax code's input account, Cr supplier's payable, all in base currency at the
    /// bill date's rate. Each debit is rounded on its own and the credit is their sum, so the journal always balances.
    /// A line that clears what was booked at another rate debits exactly that; the difference is realised exchange gain or loss.
    /// </summary>
    private async Task<Result> PostAsync(ApBill bill, CancellationToken ct)
    {
        var supplier = await suppliers.GetAsync(bill.SupplierCode, false, ct);
        var baseCurrency = await currencies.GetBaseAsync(ct);
        if (supplier is null || baseCurrency is null)
        {
            return supplier is null ? LedgerErrors.SupplierNotFound(bill.SupplierCode) : LedgerErrors.BaseCurrencyMissing;
        }

        var conversion = await exchange.ConvertToBaseAsync(bill.CurrencyCode, bill.GrossTotal, bill.BillDate, ct);
        if (conversion.IsFailure)
        {
            return conversion.Error;
        }

        var rate = conversion.Value.Rate;
        var debits = new Dictionary<string, decimal>();
        void Debit(string account, decimal amount) => debits[account] = debits.GetValueOrDefault(account) + amount;
        var fx = options.CurrentValue.RealizedFxAccountCode;

        foreach (var line in bill.Lines)
        {
            var net = baseCurrency.Round(line.Net * rate);
            Debit(line.ExpenseAccountCode, line.BaseNet ?? net);
            if (line.BaseNet is { } cleared && cleared != net)
            {
                if (string.IsNullOrWhiteSpace(fx))
                {
                    return LedgerErrors.FxAccountMissing;
                }

                Debit(fx, net - cleared);
            }

            if (line.Tax != 0 && line.TaxCode is not null)
            {
                var tax = await taxCodes.GetAsync(line.TaxCode, false, ct);
                if (tax?.InputAccountCode is null)
                {
                    return LedgerErrors.TaxCodeNotFound(line.TaxCode);
                }

                Debit(tax.InputAccountCode, baseCurrency.Round(line.Tax * rate));
            }
        }

        var lines = new List<PostingLine> { new(supplier.PayableAccountCode, 0, debits.Values.Sum(), $"{bill.SupplierCode} {bill.Number} ({bill.SupplierInvoiceNumber})") };
        lines.AddRange(debits.Where(c => c.Value != 0).Select(c => TradePosting.Line(c.Key, c.Value)));

        var journal = await posting.PostAsync(
            new PostJournalCommand(bill.BillDate, bill.Number, $"AP bill {bill.Number} {bill.SupplierCode}", lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = bill.MarkPosted(journal.Value.JournalId, rate, conversion.Value.RateDate);
        if (marked.IsFailure)
        {
            return marked;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
