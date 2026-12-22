namespace Zen36.Modules.Healthcare;

/// <summary>Section "Healthcare" of appsettings.</summary>
public sealed class HealthcareOptions
{
    public const string SectionName = "Healthcare";

    public string CurrencyCode { get; set; } = string.Empty;

    /// <summary>AR control account for patient and payer customers.</summary>
    public string ReceivableAccountCode { get; set; } = string.Empty;

    /// <summary>Patient AR customer code = prefix + patient number.</summary>
    public string PatientPrefix { get; set; } = "P";

    /// <summary>Payer AR customer code = prefix + payer code.</summary>
    public string PayerPrefix { get; set; } = "PY-";

    /// <summary>Visits without a payer are cash; this payer is created with the first cash visit.</summary>
    public string CashPayerCode { get; set; } = "CASH";

    /// <summary>Inventory warehouse drugs are dispensed from.</summary>
    public string PharmacyWarehouseCode { get; set; } = string.Empty;

    /// <summary>Ledger account debited with the cost of drugs dispensed.</summary>
    public string DrugCostAccountCode { get; set; } = string.Empty;
}
