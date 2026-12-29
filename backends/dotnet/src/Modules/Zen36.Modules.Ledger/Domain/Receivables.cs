using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>
/// A customer (wording may be "Student" or "Patient" in industry packs). Invoices and receipts are in the
/// customer's currency and post to its receivable control account. Currency and control account never change.
/// </summary>
public sealed class Customer : AuditableEntity
{
    public const int CodeMaxLength = 20;

    private Customer() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    /// <summary>Asset account that holds what this customer owes (e.g. 1100 Trade debtors).</summary>
    public string ReceivableAccountCode { get; private set; } = string.Empty;

    public int PaymentTermsDays { get; private set; }

    /// <summary>Most the customer may owe, in its currency. Null: no limit.</summary>
    public decimal? CreditLimit { get; private set; }

    public string? TaxNumber { get; private set; }

    /// <summary>Where papers are sent.</summary>
    public string? Email { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<Customer> Create(
        string code, string name, string currencyCode, string receivableAccountCode, int paymentTermsDays, decimal? creditLimit, string? taxNumber, string? email = null)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0 || normalized.Length > CodeMaxLength)
        {
            return LedgerErrors.CustomerCodeInvalid;
        }

        if (string.IsNullOrWhiteSpace(receivableAccountCode) || string.IsNullOrWhiteSpace(currencyCode))
        {
            return LedgerErrors.CustomerSetupInvalid;
        }

        var customer = new Customer
        {
            Code = normalized,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            ReceivableAccountCode = receivableAccountCode.Trim(),
            IsActive = true,
        };
        var details = customer.Update(name, paymentTermsDays, creditLimit, taxNumber, email);
        return details.IsFailure ? details.Error : customer;
    }

    public Result Update(string name, int paymentTermsDays, decimal? creditLimit, string? taxNumber, string? email = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.CustomerNameRequired;
        }

        if (paymentTermsDays is < 0 or > 365 || creditLimit < 0)
        {
            return LedgerErrors.CustomerSetupInvalid;
        }

        Name = name.Trim();
        PaymentTermsDays = paymentTermsDays;
        CreditLimit = creditLimit;
        TaxNumber = string.IsNullOrWhiteSpace(taxNumber) ? null : taxNumber.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
        {
            return LedgerErrors.CustomerAlreadyInState(Code, active: false);
        }

        IsActive = false;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return LedgerErrors.CustomerAlreadyInState(Code, active: true);
        }

        IsActive = true;
        return Result.Success();
    }
}

/// <summary>One priced invoice line, tax already worked out in the invoice currency.</summary>
public sealed record InvoiceLineSpec(string Description, string IncomeAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Tax);

/// <summary>
/// A customer invoice. Maker-checker per the approval policy ("fin.ar_invoice"); it posts to the ledger the
/// moment it becomes Approved, at the invoice date's exchange rate, which it keeps.
/// Amounts are in the invoice (customer) currency.
/// </summary>
public sealed class ArInvoice : ApprovableEntity, IOpenDocument
{
    public const string RecordType = "fin.ar_invoice";

    private readonly List<ArInvoiceLine> _lines = [];

    private ArInvoice() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public string CustomerCode { get; private set; } = string.Empty;

    public DateOnly InvoiceDate { get; private set; }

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

    Guid IOpenDocument.PartyId => CustomerId;

    DateOnly IOpenDocument.Date => InvoiceDate;

    /// <summary>Set when posted: base units per 1 invoice-currency unit, and the rate's date (null for the base currency).</summary>
    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public Guid? JournalId { get; private set; }

    public IReadOnlyList<ArInvoiceLine> Lines => _lines;

    public decimal Outstanding => GrossTotal - AmountPaid;

    public bool IsPosted => JournalId is not null;

    /// <summary>Set when another module made it (sales, procurement, edu...): its content belongs to a record there and is not corrected here.</summary>
    public string? SourceModule { get; private set; }

    public void SetSource(string sourceModule) => SourceModule = sourceModule;

    public static Result<ArInvoice> Create(
        string number, Customer customer, DateOnly invoiceDate, string? reference, string description, IReadOnlyList<InvoiceLineSpec> lines)
    {
        if (!customer.IsActive)
        {
            return LedgerErrors.CustomerInactive(customer.Code);
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            return LedgerErrors.InvoiceDescriptionRequired;
        }

        if (lines.Count == 0)
        {
            return LedgerErrors.InvoiceNeedsLines;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (l.Quantity <= 0 || l.UnitPrice < 0 || l.Net < 0 || l.Tax < 0 || string.IsNullOrWhiteSpace(l.Description) || string.IsNullOrWhiteSpace(l.IncomeAccountCode))
            {
                return LedgerErrors.InvoiceLineInvalid(i + 1);
            }
        }

        var invoice = new ArInvoice
        {
            Number = number,
            CustomerId = customer.Id,
            CustomerCode = customer.Code,
            InvoiceDate = invoiceDate,
            DueDate = invoiceDate.AddDays(customer.PaymentTermsDays),
            CurrencyCode = customer.CurrencyCode,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Description = description.Trim(),
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            invoice._lines.Add(new ArInvoiceLine(i + 1, l.Description.Trim(), l.IncomeAccountCode.Trim(), l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Tax));
        }

        invoice.NetTotal = lines.Sum(l => l.Net);
        invoice.TaxTotal = lines.Sum(l => l.Tax);
        invoice.GrossTotal = invoice.NetTotal + invoice.TaxTotal;
        if (invoice.GrossTotal <= 0)
        {
            return LedgerErrors.InvoiceZero;
        }

        return invoice;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(ArInvoice copy)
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

        CustomerId = copy.CustomerId;
        CustomerCode = copy.CustomerCode;
        InvoiceDate = copy.InvoiceDate;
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
            return LedgerErrors.InvoiceNotPostable(Number);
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
            return LedgerErrors.InvoiceNotPosted(Number);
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

public sealed class ArInvoiceLine : Entity
{
    private ArInvoiceLine() { } // EF Core

    internal ArInvoiceLine(int lineNo, string description, string incomeAccountCode, decimal quantity, decimal unitPrice, string? taxCode, decimal net, decimal tax)
    {
        LineNo = lineNo;
        Description = description;
        IncomeAccountCode = incomeAccountCode;
        Quantity = quantity;
        UnitPrice = unitPrice;
        TaxCode = taxCode;
        Net = net;
        Tax = tax;
    }

    public Guid ArInvoiceId { get; private set; }

    public int LineNo { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string IncomeAccountCode { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string? TaxCode { get; private set; }

    public decimal Net { get; private set; }

    public decimal Tax { get; private set; }
}

/// <summary>
/// Money received from a customer, in its currency, into a bank/cash account. Allocations settle invoices;
/// any rest stays as credit on the customer's account. Maker-checker per policy ("fin.ar_receipt"); posts when Approved.
/// </summary>
public sealed class ArReceipt : ApprovableEntity, ICreditSource
{
    public const string RecordType = "fin.ar_receipt";

    private readonly List<ArReceiptAllocation> _allocations = [];

    private ArReceipt() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public string CustomerCode { get; private set; } = string.Empty;

    public DateOnly ReceiptDate { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string BankAccountCode { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public Guid? JournalId { get; private set; }

    public IReadOnlyList<ArReceiptAllocation> Allocations => _allocations;

    /// <summary>What was left over and used or refunded since (see <see cref="CreditUse"/>).</summary>
    public decimal CreditUsed { get; private set; }

    /// <summary>Not used for anything yet.</summary>
    public decimal Unallocated => Amount - _allocations.Sum(a => a.Amount) - CreditUsed;

    public decimal Available => IsPosted ? Unallocated : 0;

    CreditKind ICreditSource.Kind => CreditKind.Settlement;

    Guid ICreditSource.PartyId => CustomerId;

    string ICreditSource.PartyCode => CustomerCode;

    DateOnly ICreditSource.Date => ReceiptDate;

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

    public static Result<ArReceipt> Create(
        string number, Customer customer, DateOnly receiptDate, decimal amount, int currencyDecimals, string bankAccountCode, string? reference, IReadOnlyList<AllocationSpec> allocations)
    {
        if (!customer.IsActive)
        {
            return LedgerErrors.CustomerInactive(customer.Code);
        }

        if (amount <= 0 || decimal.Round(amount, currencyDecimals) != amount)
        {
            return LedgerErrors.CurrencyAmountInvalid(customer.CurrencyCode, currencyDecimals);
        }

        if (string.IsNullOrWhiteSpace(bankAccountCode))
        {
            return LedgerErrors.ReceiptBankRequired;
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

        var receipt = new ArReceipt
        {
            Number = number,
            CustomerId = customer.Id,
            CustomerCode = customer.Code,
            ReceiptDate = receiptDate,
            CurrencyCode = customer.CurrencyCode,
            Amount = amount,
            BankAccountCode = bankAccountCode.Trim(),
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
        };
        receipt._allocations.AddRange(allocations.Select(a => new ArReceiptAllocation(a.DocumentId, a.Amount)));
        return receipt;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(ArReceipt copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        CustomerId = copy.CustomerId;
        CustomerCode = copy.CustomerCode;
        ReceiptDate = copy.ReceiptDate;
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
            return LedgerErrors.ReceiptNotPostable(Number);
        }

        JournalId = journalId;
        ExchangeRate = rate;
        RateDate = rateDate;
        return Result.Success();
    }
}

public sealed class ArReceiptAllocation : Entity
{
    private ArReceiptAllocation() { } // EF Core

    internal ArReceiptAllocation(Guid invoiceId, decimal amount)
    {
        ArInvoiceId = invoiceId;
        Amount = amount;
    }

    public Guid ArReceiptId { get; private set; }

    public Guid ArInvoiceId { get; private set; }

    public decimal Amount { get; private set; }
}
