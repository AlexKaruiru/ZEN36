using System.Reflection;
using NetArchTest.Rules;
using TestResult = NetArchTest.Rules.TestResult;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Crm;
using Zen36.Modules.Clients;
using Zen36.Modules.Desk;
using Zen36.Modules.Edms;
using Zen36.Modules.FixedAssets;
using Zen36.Modules.Hr;
using Zen36.Modules.Identity;
using Zen36.Modules.Inventory;
using Zen36.Modules.Ledger;
using Zen36.Modules.Legal;
using Zen36.Modules.Pos;
using Zen36.Modules.Education;
using Zen36.Modules.Tax;
using Zen36.Modules.Healthcare;
using Zen36.Modules.Projects;
using Zen36.Modules.Banking;
using Zen36.Modules.Reporting;
using Zen36.Modules.Procurement;
using Zen36.Modules.Sales;
using Zen36.SharedKernel;

namespace Zen36.ArchitectureTests;

/// <summary>The rules in plan.md §7 and CLAUDE.md, enforced. Add each new module to <see cref="Modules"/>.</summary>
public sealed class ArchitectureRules
{
    private static readonly Assembly SharedKernel = typeof(Entity).Assembly;

    public static TheoryData<string> Modules => new()
    {
        typeof(LedgerModule).Assembly.GetName().Name!,
        typeof(FixedAssetsModule).Assembly.GetName().Name!,
        typeof(InventoryModule).Assembly.GetName().Name!,
        typeof(ProcurementModule).Assembly.GetName().Name!,
        typeof(SalesModule).Assembly.GetName().Name!,
        typeof(HrModule).Assembly.GetName().Name!,
        typeof(EdmsModule).Assembly.GetName().Name!,
        typeof(LegalModule).Assembly.GetName().Name!,
        typeof(CrmModule).Assembly.GetName().Name!,
        typeof(PosModule).Assembly.GetName().Name!,
        typeof(IdentityModule).Assembly.GetName().Name!,
        typeof(ReportingModule).Assembly.GetName().Name!,
        typeof(EducationModule).Assembly.GetName().Name!,
        typeof(TaxModule).Assembly.GetName().Name!,
        typeof(HealthcareModule).Assembly.GetName().Name!,
        typeof(ProjectsModule).Assembly.GetName().Name!,
        typeof(BankingModule).Assembly.GetName().Name!,
        typeof(DeskModule).Assembly.GetName().Name!,
        typeof(ClientsModule).Assembly.GetName().Name!,
    };

    private static Assembly Load(string name) => Assembly.Load(name);

    private static void AssertOk(TestResult result) =>
        Assert.True(result.IsSuccessful, "Broken by: " + string.Join(", ", result.FailingTypeNames ?? []));

    /// <summary>Endpoints that only need sign-in, on purpose: the user's own session and password, and a check made in the service.</summary>
    private static readonly HashSet<string> SignInOnly =
    [
        "MeController.Me", "AuthController.ChangePassword", // the user's own session and password
        "NotificationsController.List", "NotificationsController.Count", "NotificationsController.MarkRead", "NotificationsController.Preferences",
        "NotificationsController.SetPreferences", // the user's own notifications
        "ApprovalsController.List", // only what the user may decide on, checked per kind of record
        "CompanyController.Get", // printed on every document
        "HooksController.Receive", // only the app the webhook belongs to, and the permission of its list
        "TimetablesController.Mine", // the signed-in teacher's own timetable
        // Reporting checks each report's own permission, and lists only the user's own runs and schedules without rpt.runs.view_all.
        "ReportsController.List", "ReportsController.Get", "ReportsController.Run", "ReportsController.Export",
        "ReportRunsController.List", "ReportRunsController.Get", "ReportRunsController.File", "ReportSchedulesController.List",
        "StockDocumentsController.Create", "StockDocumentsController.Correct", // the permission depends on the document kind (receipt, issue, transfer, count)
    ];

    [Theory]
    [MemberData(nameof(Modules))]
    public void Every_endpoint_needs_a_permission(string module)
    {
        static bool Has(MemberInfo m, string name) => m.GetCustomAttributes(true).Any(a => a.GetType().Name == name);
        var missing = Load(module).GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Controller", StringComparison.Ordinal))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(m => (t, m)))
            .Where(x => x.m.GetCustomAttributes(true).Any(a => a.GetType().Name.StartsWith("Http", StringComparison.Ordinal)))
            .Where(x => !Has(x.m, "RequirePermissionAttribute") && !Has(x.t, "RequirePermissionAttribute")
                && !Has(x.m, "AllowAnonymousAttribute") && !Has(x.t, "AllowAnonymousAttribute") && !SignInOnly.Contains($"{x.t.Name}.{x.m.Name}"))
            .Select(x => $"{x.t.Name}.{x.m.Name}")
            .ToList();
        Assert.True(missing.Count == 0, "No [RequirePermission]: " + string.Join(", ", missing));
    }

    [Fact]
    public void SharedKernel_depends_on_nothing_else_in_Zen36() =>
        AssertOk(Types.InAssembly(SharedKernel).Should().NotHaveDependencyOnAny(
            "Zen36.Infrastructure", "Zen36.Modules", "Zen36.Host", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore").GetResult());

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_has_no_EF_or_ASPNET(string module) =>
        AssertOk(Types.InAssembly(Load(module)).That().ResideInNamespaceContaining(".Domain")
            .Should().NotHaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Zen36.Infrastructure").GetResult());

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_use_Infrastructure(string module) =>
        AssertOk(Types.InAssembly(Load(module)).That().ResideInNamespaceContaining(".Application")
            .Should().NotHaveDependencyOnAny($"{module}.Infrastructure", "Microsoft.EntityFrameworkCore").GetResult());

    [Theory]
    [MemberData(nameof(Modules))]
    public void Controllers_do_not_touch_repositories_or_DbContext(string module) =>
        AssertOk(Types.InAssembly(Load(module)).That().ResideInNamespaceContaining(".Api")
            .Should().NotHaveDependencyOnAny($"{module}.Infrastructure", "Microsoft.EntityFrameworkCore").GetResult());

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_expose_only_contracts_and_SharedKernel(string module) =>
        AssertOk(Types.InAssembly(Load(module)).That().ResideInNamespaceContaining(".Contracts")
            .Should().NotHaveDependencyOnAny($"{module}.Domain", $"{module}.Application", $"{module}.Infrastructure").GetResult());

    [Theory]
    [MemberData(nameof(Modules))]
    public void Modules_use_other_modules_only_through_Contracts(string module)
    {
        var internals = Modules.Select(m => (string)m.Data!).Where(m => m != module)
            .SelectMany(m => new[] { $"{m}.Domain", $"{m}.Application", $"{m}.Infrastructure", $"{m}.Api" })
            .ToArray();

        if (internals.Length == 0)
        {
            return; // only one module so far
        }

        AssertOk(Types.InAssembly(Load(module)).Should().NotHaveDependencyOnAny(internals).GetResult());
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Each_module_has_one_IModule_entry_point(string module) =>
        Assert.Single(Load(module).GetTypes(), t => typeof(IModule).IsAssignableFrom(t) && !t.IsAbstract);
}
