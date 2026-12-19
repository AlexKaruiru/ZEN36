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
        "hr.rate_invalid", "Percent items need a rate 0..100; band items need bands starting at 0, rising, with rates 0..100; cap and relief 0 or more.");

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
}
