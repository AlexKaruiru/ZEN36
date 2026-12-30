using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Domain;

public static class HrErrors
{
    public static readonly Error CodeInvalid = Error.Validation("hr.code_invalid", "Codes are 1 to 20 letters, digits, '-' or '_'; names 1 to 200 characters.");

    public static readonly Error EmployeeInvalid = Error.Validation(
        "hr.employee_invalid", "Basic salary must be 0 or more (2 decimals); department and job title max 100; the exit date cannot be before the hire date.");

    public static readonly Error PayItemSetupInvalid = Error.Validation(
        "hr.pay_item_setup_invalid",
        "Earnings: Fixed or Percent of Basic, need an expense account. Deductions: need a liability account; only they can reduce taxable pay. " +
        "Employer costs: need both accounts. Taxable basis cannot be used by items that reduce taxable pay. Fixed items cannot apply to all employees.");

    public static readonly Error RateInvalid = Error.Validation(
        "hr.rate_invalid", "Percent items need a rate 0..100, and a minimum not above the cap; band items need bands starting at 0, rising, with rates 0..100; flat items need an amount; cap and relief 0 or more.");

    public static readonly Error PayrollTaxInvalid = Error.Validation(
        "hr.payroll_tax_invalid", "Income tax is a deduction by bands, health insurance a deduction, the training levy an employer cost; an earning is none of them.");

    public static readonly Error TaxNumbersInvalid = Error.Validation(
        "hr.tax_numbers_invalid", "A KRA PIN is a letter, nine digits and a letter (A012345678B); the other numbers are at most 20 letters, digits, '-' or '/'.");

    public static readonly Error TaxNumberTaken = Error.Conflict("hr.tax_number_taken", "Another employee already has this KRA PIN or ID number.");

    public static Error PayItemNotMarked(string code) => Error.Conflict(
        "hr.pay_item_not_marked", $"There is already a pay item {code}, but it does not say which tax it is for. Edit it and choose the tax, then try again.");

    public static readonly Error PeriodInvalid = Error.Validation("hr.period_invalid", "The period is the first day of a month, and the pay date is not before it.");

    public static readonly Error PayrollAccountsNotSet = Error.Rule(
        "hr.payroll_accounts_not_set", "Set Hr:SalariesExpenseAccountCode (Expense) and Hr:NetPayAccountCode (Liability) before running payroll.");

    public static readonly Error NoEmployees = Error.Rule("hr.no_employees", "No employee is active in this period.");

    public static Error EmployeeNotFound(string code) => Error.NotFound("hr.employee_not_found", $"Employee {code} was not found.");

    public static Error EmployeeExists(string code) => Error.Conflict("hr.employee_exists", $"Employee {code} already exists.");

    public static Error PayItemNotFound(string code) => Error.NotFound("hr.pay_item_not_found", $"Pay item {code} was not found.");

    public static Error PayItemExists(string code) => Error.Conflict("hr.pay_item_exists", $"Pay item {code} already exists.");

    public static Error PayItemInactive(string code) => Error.Rule("hr.pay_item_inactive", $"Pay item {code} is inactive.");

    public static Error AssignmentInvalid(string code) =>
        Error.Validation("hr.assignment_invalid", $"Pay item {code}: Fixed items need an amount 0 or more (2 decimals); other items take no amount; no item twice.");

    public static Error RateExists(string code, DateOnly from) => Error.Conflict("hr.rate_exists", $"Pay item {code} already has a rate from {from:yyyy-MM-dd}.");

    public static Error NoRate(string code, DateOnly date) => Error.Rule("hr.no_rate", $"Pay item {code} has no rate in force on {date:yyyy-MM-dd}.");

    public static Error NegativeNet(string employee) => Error.Rule("hr.negative_net", $"Employee {employee}: deductions are more than gross pay.");

    public static Error RunExists(DateOnly period) => Error.Conflict("hr.run_exists", $"Payroll for {period:yyyy-MM} already exists (reject it to run again).");

    public static Error RunNotFound(Guid id) => Error.NotFound("hr.run_not_found", $"Payroll run {id} was not found.");

    public static Error NotPostable(string number) => Error.Conflict("hr.not_postable", $"{number} is not approved or is already posted.");

    public static Error PostingFailed(string number, string reason) =>
        Error.Rule("hr.posting_failed", $"{number} is approved but the ledger refused it: {reason} Fix the cause, then post again.");

    public static Error AccountNotFound(string code) => Error.Rule("hr.account_not_found", $"GL account {code} was not found.");

    public static Error AccountInactive(string code) => Error.Rule("hr.account_inactive", $"GL account {code} is inactive.");

    public static Error AccountWrongType(string code, string wanted) => Error.Rule("hr.account_wrong_type", $"GL account {code} must be {wanted}.");

    // Leave and attendance

    public static readonly Error PhoneInvalid = Error.Validation("hr.phone_invalid", "Give the phone number with its country code, for example +254712345678.");

    public static readonly Error LeaveNoWorkingDays = Error.Rule("hr.leave_no_working_days", "There is no working day in this time: it is a rest day or a public holiday.");

    public static readonly Error NotLinked = Error.Rule("hr.not_linked", "Your sign-in is not linked to an employee yet. Ask HR to do it on your employee record.");

    public static readonly Error OwnLeave = Error.Rule("hr.own_leave", "Nobody approves their own leave.");

    public static readonly Error LeaveStarted = Error.Rule("hr.leave_started", "This leave has started. Ask HR to cancel it.");

    public static readonly Error CodeExpired = Error.Rule("hr.clock_code_expired", "This code is no longer valid. Scan the one on the screen now.");

    public static readonly Error LocationNeeded = Error.Validation("hr.location_needed", "Allow this page to see your location, then try again.");

    public static readonly Error PinWrong = Error.Rule("hr.pin_wrong", "Staff number or PIN is wrong.");

    public static readonly Error PinClosed = Error.Rule("hr.pin_closed", "Too many wrong PINs. Try again in a quarter of an hour, or ask HR for a new PIN.");

    public static readonly Error MethodOff = Error.Rule("hr.clock_method_off", "This way of clocking in is switched off in the settings.");

    public static readonly Error DeviceUnknown = Error.Unauthorized("hr.device_unknown", "Unknown device or wrong key.");

    public static readonly Error Busy = Error.Conflict("hr.busy", "Somebody else changed this at the same moment. Look again, then try once more.");

    public static Error Invalid(string message) => Error.Validation("hr.invalid", message);

    public static Error NotFound(string what) => Error.NotFound("hr.not_found", $"{what} was not found.");

    public static Error Exists(string what) => Error.Conflict("hr.exists", $"{what} already exists.");

    public static Error Taken(string what, string name) => Error.Conflict("hr.taken", $"{what} already belongs to {name}.");

    public static Error LeaveNotEmployed(string name) => Error.Rule("hr.leave_not_employed", $"{name} does not work here on all of these days.");

    public static Error LeaveOver(string number) => Error.Conflict("hr.leave_over", $"{number} was cancelled or rejected.");

    public static Error LeaveClash(string number, DateOnly from, DateOnly to) =>
        Error.Conflict("hr.leave_clash", $"There is already leave on these days: {number}, {from:yyyy-MM-dd} to {to:yyyy-MM-dd}.");

    public static Error LeaveNotEnough(string type, decimal left, decimal wanted) =>
        Error.Rule("hr.leave_not_enough", $"{type}: {left:0.##} days are left, this takes {wanted:0.##}.");

    public static Error TooFar(string place, int meters) => Error.Rule(
        "hr.too_far", $"You are {(meters < 1000 ? $"{meters} m" : $"{meters / 1000m:0.#} km")} from {place}. Only staff who may work remotely can clock in from elsewhere.");

    public static Error AlreadyClocked(ClockDirection direction, string time) =>
        Error.Conflict("hr.already_clocked", direction == ClockDirection.In ? $"You are already clocked in since {time}." : "You are not clocked in.");

    public static readonly Error ByDaysPaidInvalid = Error.Validation("hr.by_days_paid", "Only a fixed earning can go by the days paid: percentages follow the basic salary by themselves.");

    public static readonly Error LastDayFromNotice = Error.Conflict("hr.last_day_from_notice", "The last day comes from the notice: change it there.");

    public static readonly Error LeavingNotReady = Error.Conflict("hr.leaving_not_ready", "The last day has to be reached, and each thing on the list returned or charged.");

    public static readonly Error HoldFixed = Error.Conflict("hr.hold_fixed", "The payroll of those months has been made: which months wait can no longer change.");

    public static readonly Error OwnLeaving = Error.Rule("hr.own_leaving", "Somebody else has to handle your own leaving.");

    public static readonly Error NothingToPay = Error.Conflict("hr.nothing_to_pay", "There is no month left to pay: not cleared yet, not held, or paid already.");

    public static readonly Error ChargeAccountNotSet = Error.Rule("hr.charge_account_not_set", "Choose the account for things not returned in the settings (HR and payroll) first.");

    public static readonly Error OwnRecord = Error.Rule("hr.own_record", "Somebody else has to handle your own contract or suspension.");

    public static readonly Error Suspended = Error.Rule("hr.suspended", "You are suspended and cannot clock in. Ask HR.");

    public static readonly Error SuspensionPayFixed = Error.Conflict(
        "hr.suspension_pay_fixed", "A month of this suspension has been paid: the part that is paid can no longer change. End it, then enter another.");

    public static readonly Error NotLeft = Error.Conflict("hr.not_left", "They can only come back after their last day of work.");

    public static Error AlreadyBack(string code) => Error.Conflict("hr.already_back", $"They are back already, with staff number {code}.");

    public static Error ContractClosed(string number) => Error.Conflict("hr.contract_closed", $"{number} was cancelled, or a later contract took over: it cannot change.");

    public static Error ContractConfirmed(string number) => Error.Conflict("hr.contract_confirmed", $"{number} has no probation that is open.");

    public static Error SuspensionClosed(string number) => Error.Conflict("hr.suspension_closed", $"{number} has ended or was cancelled and cannot change.");

    public static Error SuspensionClash(string number) => Error.Conflict("hr.suspension_clash", $"{number} is not over by then: end it first.");

    public static Error LeavingClosed(string number) => Error.Conflict("hr.leaving_closed", $"{number} is cleared or withdrawn and cannot change.");

    public static Error NoticeExists(string name) => Error.Conflict("hr.notice_exists", $"{name} has given notice already.");
}
