package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.plain;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Error;
import java.math.RoundingMode;
import java.time.YearMonth;
import java.util.regex.Pattern;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** Same codes and messages as HrErrors in .NET. */
public final class HrErrors {

    private HrErrors() { }

    public static final Error CODE_INVALID = Error.validation("hr.code_invalid", "Codes are 1 to 20 letters, digits, '-' or '_'; names 1 to 200 characters.");

    public static final Error EMPLOYEE_INVALID = Error.validation("hr.employee_invalid", "Basic salary must be 0 or more (2 decimals); department and job title max 100; the exit date cannot be before the hire date.");

    public static final Error PAY_ITEM_SETUP_INVALID = Error.validation("hr.pay_item_setup_invalid", "Earnings: Fixed or Percent of Basic, need an expense account. Deductions: need a liability account; only they can reduce taxable pay. " + "Employer costs: need both accounts. Taxable basis cannot be used by items that reduce taxable pay. Fixed items cannot apply to all employees.");

    public static final Error RATE_INVALID = Error.validation("hr.rate_invalid", "Percent items need a rate 0..100, and a minimum not above the cap; band items need bands starting at 0, rising, with rates 0..100; flat items need an amount; cap and relief 0 or more.");

    public static final Error PAYROLL_TAX_INVALID = Error.validation("hr.payroll_tax_invalid", "Income tax is a deduction by bands, health insurance a deduction, the training levy an employer cost; an earning is none of them.");

    public static final Error TAX_NUMBERS_INVALID = Error.validation("hr.tax_numbers_invalid", "A KRA PIN is a letter, nine digits and a letter (A012345678B); the other numbers are at most 20 letters, digits, '-' or '/'.");

    public static final Error TAX_NUMBER_TAKEN = Error.conflict("hr.tax_number_taken", "Another employee already has this KRA PIN or ID number.");

    public static Error payItemNotMarked(String code) { return Error.conflict("hr.pay_item_not_marked", "There is already a pay item " + code + ", but it does not say which tax it is for. Edit it and choose the tax, then try again."); }

    public static final Error PERIOD_INVALID = Error.validation("hr.period_invalid", "The period is the first day of a month, and the pay date is not before it.");

    public static final Error PAYROLL_ACCOUNTS_NOT_SET = Error.rule("hr.payroll_accounts_not_set", "Set Hr:SalariesExpenseAccountCode (Expense) and Hr:NetPayAccountCode (Liability) before running payroll.");

    public static final Error NO_EMPLOYEES = Error.rule("hr.no_employees", "No employee is active in this period.");

    public static Error employeeNotFound(String code) { return Error.notFound("hr.employee_not_found", "Employee " + code + " was not found."); }

    public static Error employeeExists(String code) { return Error.conflict("hr.employee_exists", "Employee " + code + " already exists."); }

    public static Error payItemNotFound(String code) { return Error.notFound("hr.pay_item_not_found", "Pay item " + code + " was not found."); }

    public static Error payItemExists(String code) { return Error.conflict("hr.pay_item_exists", "Pay item " + code + " already exists."); }

    public static Error payItemInactive(String code) { return Error.rule("hr.pay_item_inactive", "Pay item " + code + " is inactive."); }

    public static Error assignmentInvalid(String code) { return Error.validation("hr.assignment_invalid", "Pay item " + code + ": Fixed items need an amount 0 or more (2 decimals); other items take no amount; no item twice."); }

    public static Error rateExists(String code, LocalDate from) { return Error.conflict("hr.rate_exists", "Pay item " + code + " already has a rate from " + from + "."); }

    public static Error noRate(String code, LocalDate date) { return Error.rule("hr.no_rate", "Pay item " + code + " has no rate in force on " + date + "."); }

    public static Error negativeNet(String employee) { return Error.rule("hr.negative_net", "Employee " + employee + ": deductions are more than gross pay."); }

    public static Error runExists(LocalDate period) { return Error.conflict("hr.run_exists", "Payroll for " + YearMonth.from(period) + " already exists (reject it to run again)."); }

    public static Error runNotFound(UUID id) { return Error.notFound("hr.run_not_found", "Payroll run " + id + " was not found."); }

    public static Error notPostable(String number) { return Error.conflict("hr.not_postable", number + " is not approved or is already posted."); }

    public static Error postingFailed(String number, String reason) { return Error.rule("hr.posting_failed", number + " is approved but the ledger refused it: " + reason + " Fix the cause, then post again."); }

    public static Error accountNotFound(String code) { return Error.rule("hr.account_not_found", "GL account " + code + " was not found."); }

    public static Error accountInactive(String code) { return Error.rule("hr.account_inactive", "GL account " + code + " is inactive."); }

    public static Error accountWrongType(String code, String wanted) { return Error.rule("hr.account_wrong_type", "GL account " + code + " must be " + wanted + "."); }

    public static final Error PHONE_INVALID = Error.validation("hr.phone_invalid", "Give the phone number with its country code, for example +254712345678.");

    public static final Error LEAVE_NO_WORKING_DAYS = Error.rule("hr.leave_no_working_days", "There is no working day in this time: it is a rest day or a public holiday.");

    public static final Error NOT_LINKED = Error.rule("hr.not_linked", "Your sign-in is not linked to an employee yet. Ask HR to do it on your employee record.");

    public static final Error OWN_LEAVE = Error.rule("hr.own_leave", "Nobody approves their own leave.");

    public static final Error LEAVE_STARTED = Error.rule("hr.leave_started", "This leave has started. Ask HR to cancel it.");

    public static final Error CODE_EXPIRED = Error.rule("hr.clock_code_expired", "This code is no longer valid. Scan the one on the screen now.");

    public static final Error LOCATION_NEEDED = Error.validation("hr.location_needed", "Allow this page to see your location, then try again.");

    public static final Error PIN_WRONG = Error.rule("hr.pin_wrong", "Staff number or PIN is wrong.");

    public static final Error PIN_CLOSED = Error.rule("hr.pin_closed", "Too many wrong PINs. Try again in a quarter of an hour, or ask HR for a new PIN.");

    public static final Error METHOD_OFF = Error.rule("hr.clock_method_off", "This way of clocking in is switched off in the settings.");

    public static final Error DEVICE_UNKNOWN = Error.unauthorized("hr.device_unknown", "Unknown device or wrong key.");

    public static final Error BUSY = Error.conflict("hr.busy", "Somebody else changed this at the same moment. Look again, then try once more.");

    public static Error invalid(String message) { return Error.validation("hr.invalid", message); }

    public static Error notFound(String what) { return Error.notFound("hr.not_found", what + " was not found."); }

    public static Error exists(String what) { return Error.conflict("hr.exists", what + " already exists."); }

    public static Error taken(String what, String name) { return Error.conflict("hr.taken", what + " already belongs to " + name + "."); }

    public static Error leaveNotEmployed(String name) { return Error.rule("hr.leave_not_employed", name + " does not work here on all of these days."); }

    public static Error leaveOver(String number) { return Error.conflict("hr.leave_over", number + " was cancelled or rejected."); }

    public static Error leaveClash(String number, LocalDate from, LocalDate to) { return Error.conflict("hr.leave_clash", "There is already leave on these days: " + number + ", " + from + " to " + to + "."); }

    public static Error leaveNotEnough(String type, BigDecimal left, BigDecimal wanted) { return Error.rule("hr.leave_not_enough", type + ": " + plain(left) + " days are left, this takes " + plain(wanted) + "."); }

    public static Error tooFar(String place, int meters) {
        var distance = meters < 1000 ? meters + " m" : plain(BigDecimal.valueOf(meters).movePointLeft(3).setScale(1, RoundingMode.HALF_UP)) + " km";
        return Error.rule("hr.too_far", "You are " + distance + " from " + place + ". Only staff who may work remotely can clock in from elsewhere.");
    }

    public static Error alreadyClocked(ClockDirection direction, String time) {
        return Error.conflict("hr.already_clocked", direction == ClockDirection.In ? "You are already clocked in since " + time + "." : "You are not clocked in.");
    }

    public static final Error BY_DAYS_PAID_INVALID = Error.validation("hr.by_days_paid", "Only a fixed earning can go by the days paid: percentages follow the basic salary by themselves.");

    public static final Error LAST_DAY_FROM_NOTICE = Error.conflict("hr.last_day_from_notice", "The last day comes from the notice: change it there.");

    public static final Error LEAVING_NOT_READY = Error.conflict("hr.leaving_not_ready", "The last day has to be reached, and each thing on the list returned or charged.");

    public static final Error HOLD_FIXED = Error.conflict("hr.hold_fixed", "The payroll of those months has been made: which months wait can no longer change.");

    public static final Error OWN_LEAVING = Error.rule("hr.own_leaving", "Somebody else has to handle your own leaving.");

    public static final Error NOTHING_TO_PAY = Error.conflict("hr.nothing_to_pay", "There is no month left to pay: not cleared yet, not held, or paid already.");

    public static final Error CHARGE_ACCOUNT_NOT_SET = Error.rule("hr.charge_account_not_set", "Choose the account for things not returned in the settings (HR and payroll) first.");

    public static final Error OWN_RECORD = Error.rule("hr.own_record", "Somebody else has to handle your own contract or suspension.");

    public static final Error SUSPENDED = Error.rule("hr.suspended", "You are suspended and cannot clock in. Ask HR.");

    public static final Error SUSPENSION_PAY_FIXED = Error.conflict("hr.suspension_pay_fixed",
        "A month of this suspension has been paid: the part that is paid can no longer change. End it, then enter another.");

    public static final Error NOT_LEFT = Error.conflict("hr.not_left", "They can only come back after their last day of work.");

    public static Error alreadyBack(String code) { return Error.conflict("hr.already_back", "They are back already, with staff number " + code + "."); }

    public static Error contractClosed(String number) { return Error.conflict("hr.contract_closed", number + " was cancelled, or a later contract took over: it cannot change."); }

    public static Error contractConfirmed(String number) { return Error.conflict("hr.contract_confirmed", number + " has no probation that is open."); }

    public static Error suspensionClosed(String number) { return Error.conflict("hr.suspension_closed", number + " has ended or was cancelled and cannot change."); }

    public static Error suspensionClash(String number) { return Error.conflict("hr.suspension_clash", number + " is not over by then: end it first."); }

    public static Error leavingClosed(String number) { return Error.conflict("hr.leaving_closed", number + " is cleared or withdrawn and cannot change."); }

    public static Error noticeExists(String name) { return Error.conflict("hr.notice_exists", name + " has given notice already."); }

    static final Pattern CODE = Pattern.compile("[A-Z0-9_-]{1,20}");

    /** The code in capitals, when it is one. */
    static String checkedCode(String code) {
        var clean = code(code);
        if (!CODE.matcher(clean).matches()) {
            throw CODE_INVALID.toException();
        }
        return clean;
    }

    /** The text without spaces around it; error when it is empty or longer. */
    static String text(String value, int max, Error error) {
        if (unfit(value, max)) {
            throw error.toException();
        }
        return value.trim();
    }

    /** Null when empty. */
    static String optional(String value, int max, Error error) {
        var clean = clean(value);
        if (longer(clean, max)) {
            throw error.toException();
        }
        return clean;
    }
}
