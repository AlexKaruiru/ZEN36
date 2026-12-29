using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.Modules.Identity.Application.Services;

/// <summary>
/// Demo roles and users for trying the system, one per user level, all with the same password and no forced change.
/// The host calls this only in Development with <c>Seed:DemoUsers=true</c>; it skips the password rules, so it must never
/// run anywhere else. Anything that already exists is left alone, so it is safe to run on every start.
/// </summary>
public sealed class DemoUserSeeder(IIdentityRepository store, IIdentityUnitOfWork unitOfWork, IPasswordHasher hasher, ModuleRegistry registry, IClock clock)
{
    private const string Actor = "system:demo-seed";

    /// <summary>Role code, name, user name, and which permissions: "*" = all, "x." = every permission starting so, ".view" = every one ending so.</summary>
    public static readonly IReadOnlyList<(string Role, string Name, string User, string[] Grants)> Levels =
    [
        ("ADMIN", "Administrator", "admin", ["*"]),
        ("ACCOUNTANT", "Accountant", "accountant", ["fin.", "fa.", "tax.", "-tax.returns.file", "prj.billing", "rpt.schedules.manage", "core.mail.send", "-fin.periods.close", "-.approve", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("APPROVER", "Approver (checker)", "approver", [".approve", ".view", "pos.shifts.view_all", "crm.opportunities.view_all", "pos.sales.void", "fin.periods.close", "fin.journals.reverse", "tax.returns.file", "prj.time.approve", "hms.lab.verify", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("HR_OFFICER", "HR officer", "hrofficer", ["hr.", "-.approve", "desk."]),
        ("PROJECT_MANAGER", "Project manager", "manager", ["prj.", "-prj.time.approve", "-prj.billing", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]), // still approves time on their own projects
        ("TEAM_MEMBER", "Project team member", "member", ["prj.time.log", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("SALES_MANAGER", "Sales manager", "salesmanager", ["crm.", "sales.", "-.approve", "core.mail.send", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("SALESPERSON", "Salesperson", "sales", ["crm.", "-crm.opportunities.view_all", "sales.orders.view", "core.mail.send", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]), // own opportunities only
        ("LEGAL_OFFICER", "Legal officer", "legal", ["legal.", "edms.", "-.approve", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("BANK_OPERATIONS", "Bank operations officer", "banking", ["bnk.", "-.approve", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("BUYER", "Purchasing officer", "buyer", ["proc.", "-.approve", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("STOREKEEPER", "Storekeeper", "store", ["inv.", "proc.receipts.edit", "proc.orders.view", "sales.deliveries.edit", "sales.orders.view", "-.approve", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("CASHIER", "Cashier", "cashier", ["pos.view", "pos.shifts.open", "pos.shifts.close", "pos.sales.create", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("SCHOOL_ADMIN", "School administrator", "school", ["edu.", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("TEACHER", "Teacher", "teacher", ["edu.students.view", "edu.marks.enter", "edu.attendance.take", "edu.results.view", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("DOCTOR", "Doctor", "doctor", ["hms.patients.view", "hms.appointments", "hms.triage", "hms.clinical", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("HOSPITAL_FRONT_DESK", "Hospital front desk", "reception", ["hms.patients.", "hms.appointments", "hms.billing", "hms.claims", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("NURSE", "Nurse", "nurse", ["hms.patients.view", "hms.triage", "hms.wards", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("LAB_TECHNICIAN", "Laboratory technician", "labtech", ["hms.patients.view", "hms.lab", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]), // somebody else confirms the results
        ("PHARMACIST", "Pharmacist", "pharmacist", ["hms.patients.view", "hms.pharmacy", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]),
        ("VIEWER", "Read only", "viewer", [".view", "pos.shifts.view_all", "crm.opportunities.view_all", "-core.", "desk.tickets.use", "hr.leave.request", "hr.attendance.clock"]), // business data only, not users or security
    ];

    /// <summary>The permissions a level gets among the switched-on modules; a grant starting with "-" takes away.</summary>
    public static IReadOnlyCollection<string> Expand(IReadOnlyCollection<string> grants, IReadOnlyCollection<string> available)
    {
        if (grants.Contains(Role.AllPermissions))
        {
            return [Role.AllPermissions];
        }

        static bool Matches(string permission, string grant) =>
            grant.StartsWith('.') ? permission.EndsWith(grant, StringComparison.Ordinal)
            : grant.EndsWith('.') ? permission.StartsWith(grant, StringComparison.Ordinal)
            : permission == grant;
        var add = grants.Where(g => !g.StartsWith('-')).ToList();
        var remove = grants.Where(g => g.StartsWith('-')).Select(g => g[1..]).ToList();
        return [.. available.Where(p => add.Any(g => Matches(p, g)) && !remove.Any(g => Matches(p, g))).Order(StringComparer.Ordinal)];
    }

    /// <summary>Creates what is missing; returns the user names created.</summary>
    public async Task<Result<IReadOnlyList<string>>> SeedAsync(string password, CancellationToken cancellationToken)
    {
        using var system = SystemActor.Begin(Actor);
        return await unitOfWork.InTransactionAsync<IReadOnlyList<string>>(async ct =>
        {
            var now = clock.UtcNow;
            var existingRoles = (await store.FindRolesAsync(Levels.Select(l => l.Role).ToList(), ct)).ToDictionary(r => r.Code, StringComparer.Ordinal);
            var created = new List<string>();
            var hash = hasher.Hash(password);
            foreach (var (code, name, userName, grants) in Levels)
            {
                if (!existingRoles.TryGetValue(code, out var role))
                {
                    role = Role.Create(code, $"{name} (demo)", Expand(grants, registry.Permissions)).Value;
                    role.AutoApprove(Actor, "Demo role (Development only)", now);
                    role.ApplyIfApproved(now);
                    store.Add(role);
                }

                if (await store.FindUserAsync(userName, ct) is not null)
                {
                    continue;
                }

                var user = AppUser.Create(userName, $"{userName}@demo.zen36.test", $"{name} (demo)", [role.Id]);
                if (user.IsFailure)
                {
                    return user.Error;
                }

                user.Value.AutoApprove(Actor, "Demo user (Development only)", now);
                user.Value.ApplyIfApproved(now);
                store.Add(user.Value);
                var credential = new UserCredential(user.Value.Id, hash, mustChange: false, now);
                credential.SetPasswordNeverExpires(true);
                store.Add(credential);
                created.Add(userName);
            }

            return await unitOfWork.TrySaveChangesAsync(ct) ? created : Error.Conflict("iam.demo_seed", "Demo users were being created at the same time.");
        }, cancellationToken);
    }
}
