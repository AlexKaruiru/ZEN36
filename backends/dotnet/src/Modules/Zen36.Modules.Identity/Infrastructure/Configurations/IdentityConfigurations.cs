using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure.Configurations;

// No-delete and append-only rules are hand-written SQL (db/postgres/migrations/iam/002_iam_guards.sql).
internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.ToTable("users", t => t.HasCheckConstraint("ck_users_lower", "user_name = lower(user_name) AND email = lower(email)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.UserName).HasMaxLength(50).IsRequired();
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Ignore(x => x.ActiveRoleIds);
        b.Ignore(x => x.ProposedRoleIds);
        b.Ignore(x => x.CanSignIn);
        b.HasIndex(x => x.UserName).IsUnique();
        b.HasIndex(x => x.Email).IsUnique();
        b.HasMany(x => x.Roles).WithOne().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Roles).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> b)
    {
        b.ToTable("user_roles");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.UserId, x.RoleId, x.IsProposed }).IsUnique();
        b.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.ToTable("roles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(30).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Ignore(x => x.ActivePermissions);
        b.Ignore(x => x.ProposedPermissions);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Permissions).WithOne().HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Permissions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.ToTable("role_permissions");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Permission).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.RoleId, x.Permission, x.IsProposed }).IsUnique();
    }
}

internal sealed class UserCredentialConfiguration : IEntityTypeConfiguration<UserCredential>
{
    public void Configure(EntityTypeBuilder<UserCredential> b)
    {
        b.ToTable("user_credentials", t => t.HasCheckConstraint("ck_user_credentials_attempts", "failed_attempts >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.PasswordHash).HasMaxLength(200).IsRequired();
        b.Property(x => x.LockReason).HasMaxLength(200);
        b.Ignore(x => x.IsLocked);
        b.HasOne<AppUser>().WithOne().HasForeignKey<UserCredential>(x => x.Id).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PasswordHistoryConfiguration : IEntityTypeConfiguration<PasswordHistoryEntry>
{
    public void Configure(EntityTypeBuilder<PasswordHistoryEntry> b)
    {
        b.ToTable("password_history");
        b.HasKey(x => x.Id);
        b.Property(x => x.PasswordHash).HasMaxLength(200).IsRequired();
        b.HasIndex(x => new { x.UserId, x.ChangedAt });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens", t => t.HasCheckConstraint("ck_refresh_tokens_expiry", "expires_at > created_at"));
        b.HasKey(x => x.Id);
        b.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        b.Property(x => x.RevokeReason).HasMaxLength(50);
        b.Property(x => x.CreatedByIp).HasMaxLength(45);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.UserId, x.FamilyId });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SecurityEventConfiguration : IEntityTypeConfiguration<SecurityEvent>
{
    public void Configure(EntityTypeBuilder<SecurityEvent> b)
    {
        b.ToTable("security_events");
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.UserName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Actor).HasMaxLength(100);
        b.Property(x => x.Ip).HasMaxLength(45);
        b.Property(x => x.Detail).HasMaxLength(500);
        b.HasIndex(x => x.At);
        b.HasIndex(x => new { x.UserId, x.At });
    }
}

internal sealed class OrgUnitConfiguration : IEntityTypeConfiguration<OrgUnit>
{
    public void Configure(EntityTypeBuilder<OrgUnit> b)
    {
        b.ToTable("org_units", t => t.HasCheckConstraint("ck_org_units_code_upper", "code = upper(code)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.Kind).IsUnique().HasFilter("kind = 'Company'");
        b.HasOne<OrgUnit>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CompanyDetailsConfiguration : IEntityTypeConfiguration<CompanyDetails>
{
    public void Configure(EntityTypeBuilder<CompanyDetails> b)
    {
        b.ToTable("company_details");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Address).HasMaxLength(300);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.Email).HasMaxLength(100);
        b.Property(x => x.Website).HasMaxLength(100);
        b.Property(x => x.TaxPin).HasMaxLength(20);
        b.Property(x => x.PaymentDetails).HasMaxLength(500);
        b.Property(x => x.Logo).HasMaxLength(CompanyDetails.MaxLogo);
        b.Property(x => x.Colour).HasMaxLength(20);
        b.HasOne<OrgUnit>().WithOne().HasForeignKey<CompanyDetails>(x => x.Id).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UserOrgScopeConfiguration : IEntityTypeConfiguration<UserOrgScope>
{
    public void Configure(EntityTypeBuilder<UserOrgScope> b)
    {
        b.ToTable("user_org_scopes");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.UserId, x.OrgUnitId }).IsUnique();
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OrgUnit>().WithMany().HasForeignKey(x => x.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SettingChangeConfiguration : IEntityTypeConfiguration<SettingChange>
{
    public void Configure(EntityTypeBuilder<SettingChange> b)
    {
        b.ToTable("setting_changes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Key).HasMaxLength(SettingChange.MaxKey).IsRequired();
        b.Property(x => x.OldValue).HasMaxLength(SettingChange.MaxValue);
        b.Property(x => x.NewValue).HasMaxLength(SettingChange.MaxValue);
        b.HasIndex(x => new { x.Key, x.VerifiedAt });
        b.HasIndex(x => x.Key).IsUnique().HasDatabaseName("ux_setting_changes_waiting").HasFilter("status = 'Pending' AND NOT is_deleted");
    }
}

internal sealed class ConnectedAppConfiguration : IEntityTypeConfiguration<ConnectedApp>
{
    public void Configure(EntityTypeBuilder<ConnectedApp> b)
    {
        b.ToTable("connected_apps");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(30).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Contact).HasMaxLength(200);
        b.Property(x => x.AllowedAddresses).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Ignore(x => x.Addresses);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AppKeyConfiguration : IEntityTypeConfiguration<AppKey>
{
    public void Configure(EntityTypeBuilder<AppKey> b)
    {
        b.ToTable("app_keys");
        b.HasKey(x => x.Id);
        b.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
        b.Property(x => x.KeyHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.CreatedBy).HasMaxLength(100).IsRequired();
        b.Property(x => x.RevokedBy).HasMaxLength(100);
        b.Property(x => x.LastAddress).HasMaxLength(45);
        b.HasIndex(x => x.Prefix).IsUnique();
        b.HasOne<ConnectedApp>().WithMany().HasForeignKey(x => x.AppId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ImportHookConfiguration : IEntityTypeConfiguration<ImportHook>
{
    public void Configure(EntityTypeBuilder<ImportHook> b)
    {
        b.ToTable("import_hooks");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Target).HasMaxLength(30).IsRequired();
        b.Property(x => x.RowsAt).HasMaxLength(200);
        b.Property(x => x.FieldsJson).HasColumnName("fields").HasColumnType("jsonb").IsRequired();
        b.Ignore(x => x.Fields);
        b.HasIndex(x => x.AppId);
        b.HasOne<ConnectedApp>().WithMany().HasForeignKey(x => x.AppId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ImportDeliveryConfiguration : IEntityTypeConfiguration<ImportDelivery>
{
    public void Configure(EntityTypeBuilder<ImportDelivery> b)
    {
        b.ToTable("import_deliveries");
        b.HasKey(x => x.Id);
        b.Property(x => x.DeliveryKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ProblemsJson).HasColumnName("problems").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.HandledBy).HasMaxLength(100);
        b.Ignore(x => x.Problems);
        b.HasIndex(x => new { x.HookId, x.DeliveryKey }).IsUnique();
        b.HasIndex(x => new { x.HookId, x.ReceivedAt });
        b.HasOne<ImportHook>().WithMany().HasForeignKey(x => x.HookId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MailMessageConfiguration : IEntityTypeConfiguration<MailMessage>
{
    public void Configure(EntityTypeBuilder<MailMessage> b)
    {
        b.ToTable("mail_messages");
        b.HasKey(x => x.Id);
        b.Property(x => x.To).HasColumnName("recipients").HasMaxLength(MailMessage.MaxTo).IsRequired();
        b.Property(x => x.ReplyTo).HasMaxLength(200);
        b.Property(x => x.Subject).HasMaxLength(MailMessage.MaxSubject).IsRequired();
        b.Property(x => x.Body).HasMaxLength(MailMessage.MaxBody).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(MailMessage.MaxReference);
        b.Property(x => x.FileName).HasMaxLength(MailMessage.MaxFileName);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.LastError).HasMaxLength(MailMessage.MaxError);
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => x.Reference);
        b.HasIndex(x => x.NextAttemptAt).HasDatabaseName("ix_mail_messages_waiting").HasFilter("status = 'Queued'");
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.UserName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Key).HasMaxLength(Notification.MaxKey).IsRequired();
        b.Property(x => x.RecordKey).HasMaxLength(100);
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Kind).HasMaxLength(40).IsRequired();
        b.Property(x => x.RecordType).HasMaxLength(50);
        b.Property(x => x.Number).HasMaxLength(Notification.MaxText).IsRequired();
        b.Property(x => x.Name).HasMaxLength(Notification.MaxText);
        b.Property(x => x.Actor).HasMaxLength(100);
        b.Property(x => x.Remarks).HasMaxLength(Notification.MaxRemarks);
        b.Property(x => x.Path).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.Key, x.UserName }).IsUnique();
        b.HasIndex(x => new { x.UserName, x.CreatedAt });
        b.HasIndex(x => x.UserName).HasDatabaseName("ix_notifications_unread").HasFilter("read_at IS NULL AND closed_at IS NULL");
        b.HasIndex(x => x.RecordKey).HasDatabaseName("ix_notifications_waiting").HasFilter("kind = 'waiting' AND closed_at IS NULL");
        b.HasIndex(x => new { x.UserName, x.MailedAt }).HasFilter("by_mail");
        b.HasIndex(x => x.CreatedAt);
    }
}

internal sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> b)
    {
        b.ToTable("notification_preferences");
        b.HasKey(x => new { x.UserName, x.Category });
        b.Property(x => x.UserName).HasMaxLength(100);
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Delivery).HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class NotificationCursorConfiguration : IEntityTypeConfiguration<NotificationCursor>
{
    public void Configure(EntityTypeBuilder<NotificationCursor> b)
    {
        b.ToTable("notification_cursor");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
    }
}
