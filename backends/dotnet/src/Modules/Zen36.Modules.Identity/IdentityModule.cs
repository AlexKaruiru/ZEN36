using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;
using Zen36.Modules.Identity.Infrastructure.Mail;
using Zen36.Modules.Identity.Infrastructure.Notifications;
using Zen36.Modules.Identity.Infrastructure.Repositories.Ef;
using Zen36.Modules.Identity.Infrastructure.Security;
using Zen36.Modules.Identity.Infrastructure;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Identity;

/// <summary>
/// Core platform (licence code "core", always on): users, roles, permissions, sign-in and security events. Every other
/// module only sees the signed-in user through ICurrentUser and the permission claims in the token.
/// </summary>
public sealed class IdentityModule : IModule
{
    public string Code => "core";

    public string Name => "Core";

    public bool AlwaysOn => true;

    /// <summary>Same as modules/core.json.</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "core.settings.view", "core.settings.edit", "core.settings.approve", "core.users.view", "core.users.manage", "core.users.approve", "core.roles.view", "core.roles.manage",
        "core.roles.approve", "core.security.view", AuditPermissions.BypassOwnerDelete, "core.org.view", "core.org.manage",
        "core.mail.send", MailService.SeeAll, "core.apps.view", "core.apps.manage", "core.apps.approve",
    ];

    private static readonly IamOptions Standard = new();

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.OneOf("Company:TimeZone", BusinessTime.DefaultZone, BusinessTime.Zones),
        Setting.Number("Iam:MaxFailedLogins", Standard.MaxFailedLogins, 1, 20), Setting.Number("Iam:PasswordMinLength", Standard.PasswordMinLength, 8, 64),
        Setting.Flag("Iam:PasswordRequireLetter", Standard.PasswordRequireLetter), Setting.Flag("Iam:PasswordRequireDigit", Standard.PasswordRequireDigit),
        Setting.Flag("Iam:PasswordRequireUppercase", Standard.PasswordRequireUppercase), Setting.Flag("Iam:PasswordRequireLowercase", Standard.PasswordRequireLowercase),
        Setting.Flag("Iam:PasswordRequireSymbol", Standard.PasswordRequireSymbol), Setting.Number("Iam:PasswordHistory", Standard.PasswordHistory, 0, 24),
        Setting.Number("Iam:PasswordExpiryDays", Standard.PasswordExpiryDays, 0, 730), Setting.Number("Iam:IdleTimeoutMinutes", Standard.IdleTimeoutMinutes, 0, 1440),
        Setting.Number("Iam:SessionMaxHours", Standard.SessionMaxHours, 0, 168),
        Setting.Number("Notifications:MailEveryMinutes", new NotificationOptions().MailEveryMinutes, 1, 1440), Setting.Number("Notifications:KeepDays", new NotificationOptions().KeepDays, 7, 3650),
        Setting.Approval(AppUser.RecordType), Setting.Approval(Role.RecordType), Setting.Approval(SettingChange.RecordType), Setting.Approval(ConnectedApp.RecordType),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<AppUser>("core.users.approve", "/settings/users/:id", AppUser.RecordType, u => u.UserName, about: u => u.DisplayName),
        ApprovalNotice.For<Role>("core.roles.approve", "/settings/roles/:id", Role.RecordType, r => r.Code, about: r => r.Name),
        ApprovalNotice.For<SettingChange>("core.settings.approve", "/settings", SettingChange.RecordType, c => c.Key, about: c => c.NewValue),
        ApprovalNotice.For<ConnectedApp>("core.apps.approve", "/settings/apps/:id", ConnectedApp.RecordType, a => a.Code, about: a => a.Name),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<IdentityDbContext>(configuration);
        services.Configure<IamOptions>(configuration.GetSection(IamOptions.SectionName));

        services.AddScoped<IIdentityRepository, EfIdentityRepository>();
        services.AddScoped<IIdentityUnitOfWork, EfIdentityUnitOfWork>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddScoped<PermissionResolver>();
        services.AddScoped<IUserPermissionSource>(sp => sp.GetRequiredService<PermissionResolver>());
        services.AddScoped<AuthService>();
        services.AddScoped<DemoUserSeeder>();
        services.AddScoped<IAuthService>(sp => sp.GetRequiredService<AuthService>());
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<Contracts.IUserDirectory, UserDirectory>();
        services.AddScoped<OrganisationService>();
        services.AddScoped<Contracts.IOrganisation>(sp => sp.GetRequiredService<OrganisationService>());

        services.AddScoped<IAppStore, EfAppStore>();
        services.AddScoped<IHookStore, EfHookStore>();
        services.AddScoped<ImportHookService>();
        services.AddSingleton<AppCallCounter>();
        services.AddScoped<ConnectedAppService>();
        services.AddScoped<IAppKeySource>(sp => sp.GetRequiredService<ConnectedAppService>());

        services.AddScoped<ISettingStore, EfSettingStore>();
        services.AddScoped<SettingsService>();
        services.AddSingleton<SettingsLoader>();
        services.AddHostedService(sp => sp.GetRequiredService<SettingsLoader>());

        services.Configure<MailOptions>(configuration.GetSection(MailOptions.SectionName));
        // A relative path is under the application's folder, wherever it was started from.
        services.AddOptions<MailOptions>().PostConfigure<IHostEnvironment>((o, host) =>
            o.PickupFolder = o.HasFolder ? Path.GetFullPath(o.PickupFolder, host.ContentRootPath) : string.Empty);
        services.AddScoped<IMailStore, EfMailStore>();
        services.AddSingleton<IMailTransport, SmtpMailTransport>();
        services.AddScoped<MailService>();
        services.AddHostedService<MailWorker>();

        services.ConfigureLive<NotificationOptions>(configuration.GetSection(NotificationOptions.SectionName));
        services.AddScoped<INotificationStore, EfNotificationStore>();
        services.AddScoped<NotificationService>();
        services.AddScoped<NotificationDispatcher>();
        services.AddHostedService<NotificationWorker>();

        services.AddValidatorsFromAssemblyContaining<IdentityModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/iam/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(IdentityModule).Assembly, IdentityDbContext.SchemaName, cancellationToken);
}
