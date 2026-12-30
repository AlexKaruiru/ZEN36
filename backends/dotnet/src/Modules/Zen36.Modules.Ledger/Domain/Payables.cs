using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>
/// A supplier. Bills and payments are in the supplier's currency and post to its payable control account.
/// Currency and control account never change.
/// </summary>
public sealed class Supplier : AuditableEntity
{
    public const int CodeMaxLength = 20;

    private Supplier() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    /// <summary>Liability account that holds what we owe this supplier (e.g. 2100 Trade creditors).</summary>
    public string PayableAccountCode { get; private set; } = string.Empty;

    public int PaymentTermsDays { get; private set; }

    public string? TaxNumber { get; private set; }

    /// <summary>Where papers are sent.</summary>
    public string? Email { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<Supplier> Create(
        string code, string name, string currencyCode, string payableAccountCode, int paymentTermsDays, string? taxNumber, string? email = null)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0 || normalized.Length > CodeMaxLength)
        {
            return LedgerErrors.SupplierCodeInvalid;
        }

        if (string.IsNullOrWhiteSpace(payableAccountCode) || string.IsNullOrWhiteSpace(currencyCode))
        {
            return LedgerErrors.SupplierSetupInvalid;
        }

        var supplier = new Supplier
        {
            Code = normalized,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            PayableAccountCode = payableAccountCode.Trim(),
            IsActive = true,
        };
        var details = supplier.Update(name, paymentTermsDays, taxNumber, email);
        return details.IsFailure ? details.Error : supplier;
    }

    public Result Update(string name, int paymentTermsDays, string? taxNumber, string? email = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.SupplierNameRequired;
        }

        if (paymentTermsDays is < 0 or > 365)
        {
            return LedgerErrors.SupplierSetupInvalid;
        }

        Name = name.Trim();
        PaymentTermsDays = paymentTermsDays;
        TaxNumber = string.IsNullOrWhiteSpace(taxNumber) ? null : taxNumber.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
        {
            return LedgerErrors.SupplierAlreadyInState(Code, active: false);
        }

        IsActive = false;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return LedgerErrors.SupplierAlreadyInState(Code, active: true);
        }

        IsActive = true;
        return Result.Success();
    }
}

/// <summary>One priced bill line, tax already worked out in the bill currency.</summary>
public sealed record BillLineSpec(string Description, string ExpenseAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Tax, decimal? BaseNet = null);

/// <summary>
/// A supplier bill (their invoice to us). Maker-checker per the approval policy ("fin.ap_bill"); it posts to the ledger the
/// moment it becomes Approved, at the bill date's exchange rate, which it keeps.
/// Amounts are in the bill (supplier) currency.
/// </summary>
public sealed class ApBill : ApprovableEntity, IOpenDocument
{
    public const string RecordType = "fin.ap_bill";

    private readonly List<ApBillLine> _lines = [];

    private ApBill() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    /// <summary>The supplier's own invoice number. Unique per supplier, so the same invoice can't be booked twice.</summary>
    public string SupplierInvoiceNumber { get; private set; } = string.Empty;

    public Guid SupplierId { get; private set; }

    public string SupplierCode { get; private set; } = string.Empty;

    public DateOnly BillDate { get; private set; }

    public DateOnly DueDate { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal NetTotal { get; private set; }

    public decimal TaxTotal { get; private set; }

    public decimal GrossTotal { get; private set; }

    /// <summary>Settled so far: by money, by credit left over and by notes.</summary>
    public decimal AmountPaid { get; private set; }

    public decimal AmountCredited { get; private set; }

    Guid IOpenDocument.PartyId => SupplierId;

    DateOnly IOpenDocument.Date => BillDate;

    /// <summary>Set when posted: base units per 1 bill-currency unit, and the rate's date (null for the base currency).</summary>
    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public Guid? JournalId { get; private set; }

    public IReadOnlyList<ApBillLine> Lines => _lines;

    public decimal Outstanding => GrossTotal - AmountPaid;

    public bool IsPosted => JournalId is not null;

    /// <summary>Set when another module made it (sales, procurement, edu...): its content belongs to a record there and is not corrected here.</summary>
    public string? SourceModule { get; private set; }

    public void SetSource(string sourceModule) => SourceModule = sourceModule;

    public static Result<ApBill> Create(
        string number, Supplier supplier, string supplierInvoiceNumber, DateOnly billDate, string? reference, string description, IReadOnlyList<BillLineSpec> lines)
    {
        if (!supplier.IsActive)
        {
            return LedgerErrors.SupplierInactive(supplier.Code);
        }

        if (string.IsNullOrWhiteSpace(supplierInvoiceNumber) || supplierInvoiceNumber.Trim().Length > 50)
        {
            return LedgerErrors.SupplierInvoiceNumberRequired;
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            return LedgerErrors.BillDescriptionRequired;
        }

        if (lines.Count == 0)
        {
            return LedgerErrors.BillNeedsLines;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (l.Quantity <= 0 || l.UnitPrice < 0 || l.Net < 0 || l.Tax < 0 || l.BaseNet < 0 || string.IsNullOrWhiteSpace(l.Description) || string.IsNullOrWhiteSpace(l.ExpenseAccountCode))
            {
                return LedgerErrors.BillLineInvalid(i + 1);
            }
        }

        var bill = new ApBill
        {
            Number = number,
            SupplierInvoiceNumber = supplierInvoiceNumber.Trim(),
            SupplierId = supplier.Id,
            SupplierCode = supplier.Code,
            BillDate = billDate,
            DueDate = billDate.AddDays(supplier.PaymentTermsDays),
            CurrencyCode = supplier.CurrencyCode,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Description = description.Trim(),
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            bill._lines.Add(new ApBillLine(i + 1, l.Description.Trim(), l.ExpenseAccountCode.Trim(), l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Tax, l.BaseNet));
        }

        bill.NetTotal = lines.Sum(l => l.Net);
        bill.TaxTotal = lines.Sum(l => l.Tax);
        bill.GrossTotal = bill.NetTotal + bill.TaxTotal;
        if (bill.GrossTotal <= 0)
        {
            return LedgerErrors.BillZero;
        }

        return bill;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(ApBill copy)
    {
        if (SourceModule is not null)
        {
            return LedgerErrors.FromOtherModule(Number);
        }

        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        SupplierInvoiceNumber = copy.SupplierInvoiceNumber;
        SupplierId = copy.SupplierId;
        SupplierCode = copy.SupplierCode;
        BillDate = copy.BillDate;
        DueDate = copy.DueDate;
        CurrencyCode = copy.CurrencyCode;
        Reference = copy.Reference;
        Description = copy.Description;
        NetTotal = copy.NetTotal;
        TaxTotal = copy.TaxTotal;
        GrossTotal = copy.GrossTotal;
        _lines.Clear();
        _lines.AddRange(copy._lines);
        MarkEdited();
        return Result.Success();
    }

    public Result MarkPosted(Guid journalId, decimal rate, DateOnly? rateDate)
    {
        if (Status != ApprovalStatus.Approved || IsPosted)
        {
            return LedgerErrors.BillNotPostable(Number);
        }

        JournalId = journalId;
        ExchangeRate = rate;
        RateDate = rateDate;
        return Result.Success();
    }

    public Result ApplyPayment(decimal amount)
    {
        if (!IsPosted)
        {
            return LedgerErrors.BillNotPosted(Number);
        }

        if (amount <= 0 || amount > Outstanding)
        {
            return LedgerErrors.AllocationTooLarge(Number, Outstanding);
        }

        AmountPaid += amount;
        return Result.Success();
    }

    /// <inheritdoc />
    public Result AddCredited(decimal amount)
    {
        if (amount <= 0 || amount > GrossTotal - AmountCredited)
        {
            return LedgerErrors.NoteTooLarge(Number, GrossTotal - AmountCredited);
        }

        AmountCredited += amount;
        return Result.Success();
    }
}

public sealed class ApBillLine : Entity
{
    private ApBillLine() { } // EF Core

    internal ApBillLine(int lineNo, string description, string expenseAccountCode, decimal quantity, decimal unitPrice, string? taxCode, decimal net, decimal tax, decimal? baseNet)
    {
        LineNo = lineNo;
        Description = description;
        ExpenseAccountCode = expenseAccountCode;
        Quantity = quantity;
        UnitPrice = unitPrice;
        TaxCode = taxCode;
        Net = net;
        Tax = tax;
        BaseNet = baseNet;
    }

    public Guid ApBillId { get; private set; }

    public int LineNo { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string ExpenseAccountCode { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string? TaxCode { get; private set; }

    public decimal Net { get; private set; }

    public decimal Tax { get; private set; }

    /// <summary>What it clears in the base currency, when another module booked that before at another rate; null: at the bill's rate.</summary>
    public decimal? BaseNet { get; private set; }
}

/// <summary>
/// Money paid to a supplier, in its currency, from a bank/cash account. Allocations settle bills;
/// any rest is an advance to the supplier. Maker-checker per policy ("fin.ap_payment"); posts when Approved.
/// </summary>
public sealed class ApPayment : ApprovableEntity, ICreditSource
{
    public const string RecordType = "fin.ap_payment";

    private readonly List<ApPaymentAllocation> _allocations = [];

    private ApPayment() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid SupplierId { get; private set; }

    public string SupplierCode { get; private set; } = string.Empty;

    public DateOnly PaymentDate { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string BankAccountCode { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public Guid? JournalId { get; private set; }

    public IReadOnlyList<ApPaymentAllocation> Allocations => _allocations;

    /// <summary>What was left over and used or refunded since (see <see cref="CreditUse"/>).</summary>
    public decimal CreditUsed { get; private set; }

    /// <summary>Not used for anything yet.</summary>
    public decimal Unallocated => Amount - _allocations.Sum(a => a.Amount) - CreditUsed;

    public decimal Available => IsPosted ? Unallocated : 0;

    CreditKind ICreditSource.Kind => CreditKind.Settlement;

    Guid ICreditSource.PartyId => SupplierId;

    string ICreditSource.PartyCode => SupplierCode;

    DateOnly ICreditSource.Date => PaymentDate;

    public Result UseCredit(decimal amount)
    {
        if (amount <= 0 || amount > Available)
        {
            return LedgerErrors.CreditTooSmall(Number, Available);
        }

        CreditUsed += amount;
        return Result.Success();
    }

    public bool IsPosted => JournalId is not null;

    public static Result<ApPayment> Create(
        string number, Supplier supplier, DateOnly paymentDate, decimal amount, int currencyDecimals, string bankAccountCode, string? reference, IReadOnlyList<AllocationSpec> allocations)
    {
        if (!supplier.IsActive)
        {
            return LedgerErrors.SupplierInactive(supplier.Code);
        }

        if (amount <= 0 || decimal.Round(amount, currencyDecimals) != amount)
        {
            return LedgerErrors.CurrencyAmountInvalid(supplier.CurrencyCode, currencyDecimals);
        }

        if (string.IsNullOrWhiteSpace(bankAccountCode))
        {
            return LedgerErrors.PaymentBankRequired;
        }

        if (allocations.Any(a => a.Amount <= 0 || decimal.Round(a.Amount, currencyDecimals) != a.Amount)
            || allocations.Select(a => a.DocumentId).Distinct().Count() != allocations.Count)
        {
            return LedgerErrors.AllocationsInvalid;
        }

        if (allocations.Sum(a => a.Amount) > amount)
        {
            return LedgerErrors.AllocationsExceedReceipt;
        }

        var payment = new ApPayment
        {
            Number = number,
            SupplierId = supplier.Id,
            SupplierCode = supplier.Code,
            PaymentDate = paymentDate,
            CurrencyCode = supplier.CurrencyCode,
            Amount = amount,
            BankAccountCode = bankAccountCode.Trim(),
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
        };
        payment._allocations.AddRange(allocations.Select(a => new ApPaymentAllocation(a.DocumentId, a.Amount)));
        return payment;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(ApPayment copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        SupplierId = copy.SupplierId;
        SupplierCode = copy.SupplierCode;
        PaymentDate = copy.PaymentDate;
        CurrencyCode = copy.CurrencyCode;
        Amount = copy.Amount;
        BankAccountCode = copy.BankAccountCode;
        Reference = copy.Reference;
        _allocations.Clear();
        _allocations.AddRange(copy._allocations);
        MarkEdited();
        return Result.Success();
    }

    public Result MarkPosted(Guid journalId, decimal rate, DateOnly? rateDate)
    {
        if (Status != ApprovalStatus.Approved || IsPosted)
        {
            return LedgerErrors.PaymentNotPostable(Number);
        }

        JournalId = journalId;
        ExchangeRate = rate;
        RateDate = rateDate;
        return Result.Success();
    }
}

public sealed class ApPaymentAllocation : Entity
{
    private ApPaymentAllocation() { } // EF Core

    internal ApPaymentAllocation(Guid billId, decimal amount)
    {
        ApBillId = billId;
        Amount = amount;
    }

    public Guid ApPaymentId { get; private set; }

    public Guid ApBillId { get; private set; }

    public decimal Amount { get; private set; }
}
