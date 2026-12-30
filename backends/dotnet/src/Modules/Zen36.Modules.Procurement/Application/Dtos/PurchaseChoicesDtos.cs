namespace Zen36.Modules.Procurement.Application.Dtos;

public sealed record PurchaseChoiceDto(string Code, string Name, bool IsActive);

/// <param name="TracksBatches">Receiving it needs batches.</param>
public sealed record PurchaseItemChoiceDto(string Code, string Name, bool IsActive, bool TracksBatches);

public sealed record PurchaseSupplierChoiceDto(string Code, string Name, string CurrencyCode, bool IsActive);

public sealed record PurchaseTaxChoiceDto(string Code, string Name, decimal Rate);

/// <summary>Suppliers, items and warehouses also when no longer in use: old records still name them.</summary>
/// <param name="Accounts">Expense and asset accounts, for what is not kept in stock.</param>
public sealed record PurchaseChoicesDto(
    IReadOnlyList<PurchaseSupplierChoiceDto> Suppliers, IReadOnlyList<PurchaseItemChoiceDto> Items, IReadOnlyList<PurchaseChoiceDto> Warehouses,
    IReadOnlyList<PurchaseChoiceDto> Accounts, IReadOnlyList<PurchaseTaxChoiceDto> TaxCodes);
