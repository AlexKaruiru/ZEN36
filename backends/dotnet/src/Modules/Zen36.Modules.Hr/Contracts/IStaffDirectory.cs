namespace Zen36.Modules.Hr.Contracts;

/// <summary>Employees for other modules (bank access provisioning, links from schools, hospitals, projects). Read only.</summary>
public interface IStaffDirectory
{
    Task<IReadOnlyList<StaffInfo>> ListAsync(CancellationToken cancellationToken);
}

/// <param name="Department">As typed in HR; when it is an org unit code (Identity) other modules can resolve the branch from it.</param>
public sealed record StaffInfo(string Code, string Name, string? Department, string? JobTitle, DateOnly HireDate, DateOnly? ExitDate)
{
    /// <summary>Hired on or before the date and not yet left (the exit date is the last day worked).</summary>
    public bool IsActiveOn(DateOnly date) => HireDate <= date && (ExitDate is null || ExitDate >= date);
}
