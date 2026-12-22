using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Hr.Contracts;
using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Infrastructure;

internal sealed class EfStaffDirectory(HrDbContext db) : IStaffDirectory
{
    public async Task<IReadOnlyList<StaffInfo>> ListAsync(CancellationToken cancellationToken) =>
        await db.Set<Employee>().AsNoTracking().OrderBy(e => e.Code)
            .Select(e => new StaffInfo(e.Code, e.Name, e.Department, e.JobTitle, e.HireDate, e.ExitDate)).ToListAsync(cancellationToken);
}
