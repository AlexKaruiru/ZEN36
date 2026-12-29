package com.zen36.identity.application;

import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.ConnectedApp;
import com.zen36.identity.domain.Role;
import com.zen36.identity.domain.SettingChange;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.sharedkernel.BusinessTime;
import java.util.List;
import org.springframework.stereotype.Component;

/** What the core adds to settings, notifications and the waiting list; the same as IdentityModule in .NET. */
@Component
class IdentityParts implements ModuleParts {

    private static final IamOptions STANDARD = new IamOptions(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    @Override
    public String code() { return "core"; }

    @Override
    public List<SettingDefinition> settings() {
        var news = new NotificationOptions(null, null, null);
        return List.of(
            SettingDefinition.oneOf("Company:TimeZone", BusinessTime.DEFAULT_ZONE, BusinessTime.ZONES),
            SettingDefinition.number("Iam:MaxFailedLogins", STANDARD.maxFailedLogins(), 1, 20), SettingDefinition.number("Iam:PasswordMinLength", STANDARD.passwordMinLength(), 8, 64),
            SettingDefinition.flag("Iam:PasswordRequireLetter", STANDARD.passwordRequireLetter()), SettingDefinition.flag("Iam:PasswordRequireDigit", STANDARD.passwordRequireDigit()),
            SettingDefinition.flag("Iam:PasswordRequireUppercase", STANDARD.passwordRequireUppercase()), SettingDefinition.flag("Iam:PasswordRequireLowercase", STANDARD.passwordRequireLowercase()),
            SettingDefinition.flag("Iam:PasswordRequireSymbol", STANDARD.passwordRequireSymbol()), SettingDefinition.number("Iam:PasswordHistory", STANDARD.passwordHistory(), 0, 24),
            SettingDefinition.number("Iam:PasswordExpiryDays", STANDARD.passwordExpiryDays(), 0, 730), SettingDefinition.number("Iam:IdleTimeoutMinutes", STANDARD.idleTimeoutMinutes(), 0, 1440),
            SettingDefinition.number("Iam:SessionMaxHours", STANDARD.sessionMaxHours(), 0, 168),
            SettingDefinition.number("Notifications:MailEveryMinutes", news.mailEveryMinutes(), 1, 1440), SettingDefinition.number("Notifications:KeepDays", news.keepDays(), 7, 3650),
            SettingDefinition.approval(AppUser.RECORD_TYPE), SettingDefinition.approval(Role.RECORD_TYPE), SettingDefinition.approval(SettingChange.RECORD_TYPE),
            SettingDefinition.approval(ConnectedApp.RECORD_TYPE));
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(
            ApprovalNotice.of(AppUser.class, "core.users.approve", "/settings/users/:id", AppUser.RECORD_TYPE, AppUser::getUserName).about(AppUser::getDisplayName),
            ApprovalNotice.of(Role.class, "core.roles.approve", "/settings/roles/:id", Role.RECORD_TYPE, Role::getCode).about(Role::getName),
            ApprovalNotice.of(SettingChange.class, "core.settings.approve", "/settings", SettingChange.RECORD_TYPE, SettingChange::getKey).about(SettingChange::getNewValue),
            ApprovalNotice.of(ConnectedApp.class, "core.apps.approve", "/settings/apps/:id", ConnectedApp.RECORD_TYPE, ConnectedApp::getCode).about(ConnectedApp::getName));
    }
}
