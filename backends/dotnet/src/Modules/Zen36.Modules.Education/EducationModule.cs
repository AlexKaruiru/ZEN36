using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Education.Application;
using Zen36.Modules.Education.Infrastructure;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Education;

/// <summary>Registers the school pack (licence code "edu"). Needs the Ledger ("fin") for fee invoices (AR).</summary>
public sealed class EducationModule : IModule
{
    public string Code => "edu";

    public string Name => "Education (schools)";

    /// <summary>Same as modules/edu.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "edu.setup.manage", "edu.students.view", "edu.students.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.exams.manage", "edu.marks.enter", "edu.exams.publish", "edu.results.view", "edu.reports.view", "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Account("Education:ReceivableAccountCode", "Asset"), Setting.Choice("Education:RankBy", new EducationOptions().RankBy),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<EducationDbContext>(configuration);
        services.ConfigureLive<EducationOptions>(configuration.GetSection(EducationOptions.SectionName));

        services.AddScoped<IEducationRepository, EfEducationRepository>();
        services.AddScoped<IEducationUnitOfWork, EfEducationUnitOfWork>();
        services.AddScoped<ISchoolService, SchoolService>();
        services.AddScoped<IImportTarget>(sp => new ImportTarget<AdmitStudentRequest>("students", sp.GetRequiredService<ISchoolService>().ImportStudentsAsync));
        services.AddScoped<SchoolDeskService>();
        services.AddScoped<IBoardingService, BoardingService>();
        services.AddScoped<ITimetableService, TimetableService>();
        services.AddScoped<IFeeAccountService, FeeAccountService>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<ExamService>();
        services.AddScoped<IExamService>(sp => sp.GetRequiredService<ExamService>());
        services.AddScoped<Zen36.SharedKernel.Reporting.IReportSource, EduReportSource>();
    }

    /// <summary>Runs db/postgres/migrations/edu/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(EducationModule).Assembly, EducationDbContext.SchemaName, cancellationToken);
}
