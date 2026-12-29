using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Dtos;

/// <summary>Hand-written mapping (no AutoMapper). Entities never leave the module; DTOs do.</summary>
public static class LedgerMappings
{
    public static AccountDto ToDto(this Account a) => new(a.Id, a.Code, a.Name, a.Type, a.IsActive);

    public static BudgetDto ToDto(this Budget b)
    {
        var lines = b.Lines
            .GroupBy(l => l.AccountCode)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var amounts = new decimal[b.Months];
                foreach (var l in g)
                {
                    amounts[l.MonthIndex] = l.Amount;
                }

                return new BudgetLineDto(g.Key, amounts, amounts.Sum());
            })
            .ToList();
        return new BudgetDto(b.Id, b.Code, b.Name, b.StartMonth, b.Months, b.EndDate, lines.Sum(l => l.Total), b.Status, b.VerifiedBy, b.VerifiedAt, b.VerifierRemarks, b.Maker, lines);
    }

    public static BankAccountDto ToDto(this BankAccount b) =>
        new(b.Id, b.Code, b.Name, b.BankName, b.AccountNumberLast4, b.CurrencyCode, b.GlAccountCode, b.IsActive);

    public static BankEntryDto ToDto(this BankEntry e) => new(
        e.Id, e.Number, e.BankAccountCode, e.Kind, e.EntryDate, e.Amount, e.CounterAccountCode, e.ToBankAccountCode,
        e.Description, e.Reference, e.JournalId, e.Status, e.VerifiedBy, e.VerifiedAt, e.VerifierRemarks, e.CreatedBy, e.CreatedAt, e.Maker, e.ChangedAt);

    public static StatementLineDto ToDto(this BankStatementLine l) =>
        new(l.Id, l.LineDate, l.Description, l.Reference, l.Amount, l.MatchedJournalLineId);

    public static BookLineDto ToDto(this BookLine b) => new(b.JournalLineId, b.JournalNumber, b.EntryDate, b.Description, b.Amount, b.Matched);

    public static CustomerDto ToDto(this Customer c) =>
        new(c.Id, c.Code, c.Name, c.CurrencyCode, c.ReceivableAccountCode, c.PaymentTermsDays, c.CreditLimit, c.TaxNumber, c.Email, c.IsActive);

    public static InvoiceDto ToDto(this ArInvoice i) => new(
        i.Id, i.Number, i.CustomerCode, i.InvoiceDate, i.DueDate, i.CurrencyCode, i.Reference, i.Description,
        i.NetTotal, i.TaxTotal, i.GrossTotal, i.AmountPaid, i.AmountCredited, i.Outstanding, i.ExchangeRate, i.RateDate, i.JournalId,
        i.Status, i.VerifiedBy, i.VerifiedAt, i.VerifierRemarks, i.CreatedBy, i.CreatedAt, i.Maker, i.ChangedAt, i.SourceModule,
        i.Lines.OrderBy(l => l.LineNo).Select(l => new InvoiceLineDto(l.LineNo, l.Description, l.IncomeAccountCode, l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Tax)).ToList());

    public static ReceiptDto ToDto(this ArReceipt r) => new(
        r.Id, r.Number, r.CustomerCode, r.ReceiptDate, r.CurrencyCode, r.Amount, r.Unallocated, r.BankAccountCode, r.Reference,
        r.ExchangeRate, r.RateDate, r.JournalId, r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt, r.Maker, r.ChangedAt,
        r.Allocations.Select(a => new AllocationDto(a.ArInvoiceId, a.Amount)).ToList());

    public static SupplierDto ToDto(this Supplier c) =>
        new(c.Id, c.Code, c.Name, c.CurrencyCode, c.PayableAccountCode, c.PaymentTermsDays, c.TaxNumber, c.Email, c.IsActive);

    public static BillDto ToDto(this ApBill i) => new(
        i.Id, i.Number, i.SupplierInvoiceNumber, i.SupplierCode, i.BillDate, i.DueDate, i.CurrencyCode, i.Reference, i.Description,
        i.NetTotal, i.TaxTotal, i.GrossTotal, i.AmountPaid, i.AmountCredited, i.Outstanding, i.ExchangeRate, i.RateDate, i.JournalId,
        i.Status, i.VerifiedBy, i.VerifiedAt, i.VerifierRemarks, i.CreatedBy, i.CreatedAt, i.Maker, i.ChangedAt, i.SourceModule,
        i.Lines.OrderBy(l => l.LineNo).Select(l => new BillLineDto(l.LineNo, l.Description, l.ExpenseAccountCode, l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Tax)).ToList());

    public static PaymentDto ToDto(this ApPayment r) => new(
        r.Id, r.Number, r.SupplierCode, r.PaymentDate, r.CurrencyCode, r.Amount, r.Unallocated, r.BankAccountCode, r.Reference,
        r.ExchangeRate, r.RateDate, r.JournalId, r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt, r.Maker, r.ChangedAt,
        r.Allocations.Select(a => new PaymentAllocationDto(a.ApBillId, a.Amount)).ToList());

    public static CurrencyDto ToDto(this Currency c) => new(c.Id, c.Code, c.Name, c.DecimalPlaces, c.IsBase, c.IsActive);

    public static ExchangeRateDto ToDto(this ExchangeRate r) =>
        new(r.Id, r.CurrencyCode, r.RateDate, r.Rate, r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.Maker);

    public static TaxCodeDto ToDto(this TaxCode t) => new(t.Id, t.Code, t.Name, t.Rate, t.OutputAccountCode, t.InputAccountCode, t.IsActive, t.Status, t.VerifiedBy, t.VerifiedAt, t.VerifierRemarks, t.Maker);

    public static PostingRuleDto ToDto(this PostingRule r) => new(
        r.Id,
        r.Code,
        r.Description,
        r.Status,
        r.VerifiedBy,
        r.VerifiedAt,
        r.VerifierRemarks,
        r.Maker,
        r.Lines.OrderBy(l => l.LineNo).Select(l => new PostingRuleLineDto(l.LineNo, l.Side, l.AccountCode, l.AmountKey, l.Memo)).ToList());

    public static PostingRuleLineSpec ToSpec(this PostingRuleLineRequest l) => new(l.Side, l.AccountCode, l.AmountKey, l.Memo);

    public static FiscalPeriodDto ToDto(this FiscalPeriod p) => new(p.Id, p.Code, p.StartDate, p.EndDate, p.Status);

    public static JournalEntryDto ToDto(this JournalEntry e) => new(
        e.Id,
        e.Number,
        e.EntryDate,
        e.Reference,
        e.Description,
        e.Status,
        e.ReversesJournalId,
        e.TotalDebit,
        e.TotalCredit,
        e.Lines.OrderBy(l => l.LineNo).Select(l => new JournalLineDto(l.AccountId, l.AccountCode, l.Debit, l.Credit, l.Memo)).ToList(),
        e.ReversedByJournalId,
        e.SourceModule,
        e.CreatedBy,
        e.CreatedAt);
}
