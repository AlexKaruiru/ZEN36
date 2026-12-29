namespace Zen36.SharedKernel.Payroll;

/// <summary>
/// What approved payroll owes for a monthly tax. Provided by HR; Tax asks for it without needing HR, which a client may not have.
/// </summary>
public interface IPayrollTaxSource
{
    /// <param name="code">"PAYE", "NSSF", "SHIF", "AHL" or "NITA".</param>
    /// <returns>Null: not a payroll tax, or nothing approved for that month.</returns>
    Task<decimal?> OwedAsync(string code, int year, int month, CancellationToken cancellationToken);
}
