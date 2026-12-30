using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "iam";

    public DbSet<AppUser> Users => Set<AppUser>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserCredential> Credentials => Set<UserCredential>();

    public DbSet<PasswordHistoryEntry> PasswordHistory => Set<PasswordHistoryEntry>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();

    public DbSet<OrgUnit> OrgUnits => Set<OrgUnit>();

    public DbSet<CompanyDetails> CompanyDetails => Set<CompanyDetails>();

    public DbSet<UserOrgScope> UserOrgScopes => Set<UserOrgScope>();

    public DbSet<SettingChange> SettingChanges => Set<SettingChange>();

    public DbSet<MailMessage> MailMessages => Set<MailMessage>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<NotificationCursor> NotificationCursors => Set<NotificationCursor>();

    public DbSet<ConnectedApp> ConnectedApps => Set<ConnectedApp>();

    public DbSet<AppKey> AppKeys => Set<AppKey>();

    public DbSet<ImportHook> ImportHooks => Set<ImportHook>();

    public DbSet<ImportDelivery> ImportDeliveries => Set<ImportDelivery>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
}
