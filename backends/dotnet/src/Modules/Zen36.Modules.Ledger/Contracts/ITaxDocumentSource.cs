namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// A module that sells without customer invoices (till receipts) adds its taxed sales to <see cref="ITaxRegister"/> with
/// this, so that they reach the VAT return and eTIMS.
/// </summary>
public interface ITaxDocumentSource
{
    /// <summary>Posted documents dated from..to in base currency. TaxRate may stay 0: the register fills it in from the tax code.</summary>
    Task<IReadOnlyList<TaxDocument>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
