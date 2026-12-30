package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.hr.domain.LeaveRequest;
import com.zen36.hr.domain.PayrollRun;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What HR adds to settings, notifications and the waiting list; the same as HrModule in .NET. */
@Configuration(proxyBeanMethods = false)
class HrParts implements ModuleParts {

    @Bean
    static Live<HrOptions> liveHrOptions(Environment environment, SettingOverrides overrides) { return new Live<>(HrOptions.class, "zen36.hr", environment, overrides); }

    @Override
    public String code() { return "hr"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.approval(PayrollRun.RECORD_TYPE), SettingDefinition.approval(LeaveRequest.RECORD_TYPE),
            SettingDefinition.account("Hr:SalariesExpenseAccountCode", "Expense"), SettingDefinition.account("Hr:NetPayAccountCode", "Liability"),
            SettingDefinition.flag("Hr:ClockWith:Scan", true), SettingDefinition.flag("Hr:ClockWith:AtPlace", true), SettingDefinition.flag("Hr:ClockWith:Remote", true),
            SettingDefinition.flag("Hr:ClockWith:App", false), SettingDefinition.flag("Hr:ClockWith:Pin", false), SettingDefinition.flag("Hr:ClockWith:Biometric", false),
            SettingDefinition.flag("Hr:ClockWith:Card", false), SettingDefinition.flag("Hr:ClockWith:Ussd", false),
            SettingDefinition.flag("Hr:PayOnlyDaysEmployed", true), SettingDefinition.flag("Hr:DeductUnpaidLeave", true), SettingDefinition.flag("Hr:DeductAbsence", false),
            SettingDefinition.flag("Hr:HoldPayOnNotice", false), SettingDefinition.account("Hr:NotReturnedAccountCode", "Income"), SettingDefinition.flag("Hr:LimitDeductions", true),
            SettingDefinition.flag("Hr:CloseSignInAfterLeaving", true), SettingDefinition.number("Hr:RemindDays", 30, 0, 366), SettingDefinition.number("Hr:MostProbationMonths", 12, 0, 60),
            SettingDefinition.number("Hr:LateAfterMinutes", 10, 0, 240));
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(
            ApprovalNotice.of(PayrollRun.class, "hr.payroll.approve", "/hr/payroll-runs/:id", PayrollRun.RECORD_TYPE, PayrollRun::getNumber).amount(PayrollRun::getNetTotal, r -> null),
            ApprovalNotice.of(LeaveRequest.class, "hr.leave.approve", "/hr/leave/:id", LeaveRequest.RECORD_TYPE, LeaveRequest::getNumber).about(LeaveRequest::getEmployeeName));
    }
}
