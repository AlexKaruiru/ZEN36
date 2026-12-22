using System.Reflection;
using NetArchTest.Rules;
using TestResult = NetArchTest.Rules.TestResult;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Crm;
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
    };

    private static Assembly Load(string name) => Assembly.Load(name);

    private static void AssertOk(TestResult result) =>
        Assert.True(result.IsSuccessful, "Broken by: " + string.Join(", ", result.FailingTypeNames ?? []));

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
