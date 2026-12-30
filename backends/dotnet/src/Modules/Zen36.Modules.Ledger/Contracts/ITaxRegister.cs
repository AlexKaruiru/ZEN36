namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// Posted sales invoices and purchase bills with their taxed lines, for tax returns and eTIMS (the `tax` module). Amounts
/// are in the base currency (document amount x its exchange rate). Read only.
/// </summary>
public interface ITaxRegister
{
    /// <summary>Posted AR invoices (sales) and AP bills (purchases) dated from..to, oldest first, with credit and debit notes as amounts below 0, and what each <see cref="ITaxDocumentSource"/> adds.</summary>
    Task<IReadOnlyList<TaxDocument>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

public enum TaxDocumentKind
{
    Sale = 1,
    Purchase = 2,
}

/// <param name="PartyInvoiceNumber">For purchases, the supplier's own invoice number (what iTax asks for).</param>
/// <param name="IsNote">A credit note to a customer (sales) or a debit note to a supplier (purchases); its amounts are below 0.</param>
/// <param name="PartyPin">Customer or supplier tax number (KRA PIN in Kenya), if recorded.</param>
public sealed record TaxDocument(
    TaxDocumentKind Kind,
    string Number,
    string? PartyInvoiceNumber,
    DateOnly Date,
    string PartyCode,
    string PartyName,
    string? PartyPin,
    string CurrencyCode,
    string Description,
    IReadOnlyList<TaxDocumentLine> Lines,
    bool IsNote = false)
{
    public decimal Net => Lines.Sum(l => l.Net);

    public decimal Tax => Lines.Sum(l => l.Tax);
}

/// <param name="TaxCode">Null for untaxed lines (out of scope).</param>
public sealed record TaxDocumentLine(string Description, string? TaxCode, decimal TaxRate, decimal Net, decimal Tax);
