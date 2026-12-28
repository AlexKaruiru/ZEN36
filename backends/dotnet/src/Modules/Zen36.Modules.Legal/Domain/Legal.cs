using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Legal.Domain;

public static class LegalErrors
{
    public static readonly Error TextInvalid = Error.Validation(
        "legal.text_invalid", "Titles and names 1 to 200 characters; type/category max 50; references max 100; notes max 1000.");

    public static readonly Error DatesInvalid = Error.Validation("legal.dates_invalid", "End dates cannot be before start dates.");

    public static readonly Error ContractTermsInvalid = Error.Validation(
        "legal.contract_terms_invalid", "Value 0 or more with a 3-letter currency; notice days 0..3650; auto-renewal needs an end date and a term of 1..120 months.");

    public static readonly Error AmountInvalid = Error.Validation("legal.amount_invalid", "Amounts are above 0 with at most 2 decimals.");

    public static readonly Error FeeTargetRequired = Error.Validation("legal.fee_target_required", "A legal fee is for one case or one contract.");

    public static readonly Error FeesAccountNotSet = Error.Rule("legal.fees_account_not_set", "Set Legal:FeesExpenseAccountCode (an Expense account), or give one on the fee.");

    public static Error ContractNotFound(Guid id) => Error.NotFound("legal.contract_not_found", $"Contract {id} was not found.");

    public static Error ContractNotActive(string number) => Error.Rule("legal.contract_not_active", $"Contract {number} is not approved and in force.");

    public static Error ContractDecided(string number) => Error.Rule("legal.contract_decided", $"Contract {number} no longer waits for approval, so its terms cannot be changed.");

    public static Error RenewalInvalid(string number) => Error.Rule("legal.renewal_invalid", $"Contract {number}: the new end date must be after the current one.");

    public static Error CaseNotFound(Guid id) => Error.NotFound("legal.case_not_found", $"Case {id} was not found.");

    public static Error CaseClosed(string number) => Error.Rule("legal.case_closed", $"Case {number} is closed.");

    public static Error ObligationNotFound(Guid id) => Error.NotFound("legal.obligation_not_found", $"Obligation {id} was not found.");

    public static Error ObligationDone(string number) => Error.Rule("legal.obligation_done", $"Obligation {number} was one-off and is already complete.");

    public static Error FeeDuplicate(string supplier, string invoice) => Error.Conflict("legal.fee_duplicate", $"Supplier {supplier} invoice {invoice} is already booked.");

    public static Error SupplierNotFound(string code) => Error.NotFound("legal.supplier_not_found", $"Supplier {code} was not found or is inactive.");

    public static Error AccountInvalid(string code) => Error.Rule("legal.account_invalid", $"GL account {code} must exist, be active and be an Expense account.");

    internal static string? Clean(string? value, int max, out bool ok)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        ok = trimmed is null || trimmed.Length <= max;
        return trimmed;
    }

    internal static bool Required(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;
}

public enum ContractState
{
    PendingApproval,
    Active,
    Expired,
    Terminated,
    Rejected,
}

/// <summary>
/// A contract in the register (approval per policy "legal.contract"). Renewals extend the end date and are kept as
/// history. Reminders flag it when the notice date (end date less notice days) is near.
/// </summary>
public sealed class LegalContract : ApprovableEntity
{
    public const string RecordType = "legal.contract";

    private readonly List<ContractRenewal> _renewals = [];

    private LegalContract() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Counterparty { get; private set; } = string.Empty;

    public string? ContractType { get; private set; }

    public string? Owner { get; private set; }

    public decimal? Value { get; private set; }

    public string? CurrencyCode { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public int NoticeDays { get; private set; }

    public bool AutoRenew { get; private set; }

    public int? RenewalTermMonths { get; private set; }

    public DateOnly? TerminatedOn { get; private set; }

    public string? TerminationReason { get; private set; }

    public IReadOnlyList<ContractRenewal> Renewals => _renewals;

    /// <summary>Last day notice can be given; null with no end date.</summary>
    public DateOnly? NoticeDate => EndDate?.AddDays(-NoticeDays);

    /// <summary>Still to be decided on: one that renews by itself stays until the renewal is recorded.</summary>
    public bool NeedsNotice(DateOnly today) =>
        NoticeDate is not null && StateOn(today) is var state && (state == ContractState.Active || (state == ContractState.Expired && AutoRenew));

    public ContractState StateOn(DateOnly today) => Status switch
    {
        ApprovalStatus.Pending => ContractState.PendingApproval,
        ApprovalStatus.Rejected => ContractState.Rejected,
        _ when TerminatedOn is not null => ContractState.Terminated,
        _ when EndDate < today => ContractState.Expired,
        _ => ContractState.Active,
    };

    public static Result<LegalContract> Create(
        string number, string title, string counterparty, string? contractType, string? owner, decimal? value, string? currency,
        DateOnly start, DateOnly? end, int noticeDays, bool autoRenew, int? renewalTermMonths)
    {
        var contract = new LegalContract { Number = number };
        var done = contract.SetTerms(title, counterparty, contractType, owner, value, currency, start, end, noticeDays, autoRenew, renewalTermMonths);
        return done.IsSuccess ? contract : done.Error;
    }

    /// <summary>Corrects a contract that still waits for approval; whoever does may then not approve it.</summary>
    public Result Correct(
        string title, string counterparty, string? contractType, string? owner, decimal? value, string? currency,
        DateOnly start, DateOnly? end, int noticeDays, bool autoRenew, int? renewalTermMonths)
    {
        if (Status != ApprovalStatus.Pending)
        {
            return LegalErrors.ContractDecided(Number);
        }

        var done = SetTerms(title, counterparty, contractType, owner, value, currency, start, end, noticeDays, autoRenew, renewalTermMonths);
        if (done.IsSuccess)
        {
            MarkEdited();
        }

        return done;
    }

    private Result SetTerms(
        string title, string counterparty, string? contractType, string? owner, decimal? value, string? currency,
        DateOnly start, DateOnly? end, int noticeDays, bool autoRenew, int? renewalTermMonths)
    {
        var type = LegalErrors.Clean(contractType, 50, out var typeOk);
        var who = LegalErrors.Clean(owner, 100, out var ownerOk);
        if (!LegalErrors.Required(title, 200) || !LegalErrors.Required(counterparty, 200) || !typeOk || !ownerOk)
        {
            return LegalErrors.TextInvalid;
        }

        if (end < start)
        {
            return LegalErrors.DatesInvalid;
        }

        var cur = currency?.Trim().ToUpperInvariant();
        if ((value is not null && (value < 0 || decimal.Round(value.Value, 2) != value || cur?.Length != 3)) || (value is null && cur is not null)
            || noticeDays is < 0 or > 3650 || (autoRenew && (end is null || renewalTermMonths is not (>= 1 and <= 120))) || (!autoRenew && renewalTermMonths is not null))
        {
            return LegalErrors.ContractTermsInvalid;
        }

        (Title, Counterparty, ContractType, Owner, Value, CurrencyCode) = (title.Trim(), counterparty.Trim(), type, who, value, cur);
        (StartDate, EndDate, NoticeDays, AutoRenew, RenewalTermMonths) = (start, end, noticeDays, autoRenew, renewalTermMonths);
        return Result.Success();
    }

    /// <summary>Extends the end date (to <paramref name="newEnd"/>, or by the renewal term when not given).</summary>
    public Result Renew(DateOnly today, DateOnly? newEnd, string? note)
    {
        var state = StateOn(today);
        if (state is not (ContractState.Active or ContractState.Expired) || EndDate is null)
        {
            return LegalErrors.ContractNotActive(Number);
        }

        var target = newEnd ?? (RenewalTermMonths is { } months ? EndDate.Value.AddMonths(months) : null);
        var cleanNote = LegalErrors.Clean(note, 1000, out var noteOk);
        if (target is null || target <= EndDate || !noteOk)
        {
            return LegalErrors.RenewalInvalid(Number);
        }

        _renewals.Add(new ContractRenewal(Id, EndDate.Value, target.Value, cleanNote));
        EndDate = target;
        return Result.Success();
    }

    public Result Terminate(DateOnly today, DateOnly on, string reason)
    {
        if (StateOn(today) != ContractState.Active)
        {
            return LegalErrors.ContractNotActive(Number);
        }

        if (!LegalErrors.Required(reason, 1000))
        {
            return LegalErrors.TextInvalid;
        }

        if (on < StartDate)
        {
            return LegalErrors.DatesInvalid;
        }

        TerminatedOn = on;
        TerminationReason = reason.Trim();
        return Result.Success();
    }
}

public sealed class ContractRenewal : AuditableEntity
{
    private ContractRenewal() { } // EF Core

    internal ContractRenewal(Guid contractId, DateOnly previousEnd, DateOnly newEnd, string? note)
    {
        ContractId = contractId;
        PreviousEndDate = previousEnd;
        NewEndDate = newEnd;
        Note = note;
    }

    public Guid ContractId { get; private set; }

    public DateOnly PreviousEndDate { get; private set; }

    public DateOnly NewEndDate { get; private set; }

    public string? Note { get; private set; }
}

public enum CaseRole
{
    Plaintiff,
    Defendant,
    Other,
}

/// <summary>A dispute, litigation or regulatory matter with its hearings and events.</summary>
public sealed class LegalCase : AuditableEntity
{
    private readonly List<CaseEvent> _events = [];

    private LegalCase() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? CaseType { get; private set; }

    public string? Forum { get; private set; }

    public string? CourtReference { get; private set; }

    public string? OpposingParty { get; private set; }

    public CaseRole OurRole { get; private set; }

    public string? Counsel { get; private set; }

    /// <summary>Estimated amount at stake (base currency), for reporting.</summary>
    public decimal? Exposure { get; private set; }

    public DateOnly OpenedOn { get; private set; }

    public DateOnly? ClosedOn { get; private set; }

    public string? Outcome { get; private set; }

    public bool IsOpen => ClosedOn is null;

    public IReadOnlyList<CaseEvent> Events => _events;

    public static Result<LegalCase> Create(
        string number, string title, string? caseType, string? forum, string? courtReference, string? opposingParty, CaseRole role, string? counsel,
        decimal? exposure, DateOnly openedOn)
    {
        var legalCase = new LegalCase { Number = number };
        var done = legalCase.Change(title, caseType, forum, courtReference, opposingParty, role, counsel, exposure, openedOn);
        return done.IsSuccess ? legalCase : done.Error;
    }

    public Result Change(
        string title, string? caseType, string? forum, string? courtReference, string? opposingParty, CaseRole role, string? counsel, decimal? exposure, DateOnly openedOn)
    {
        if (!IsOpen)
        {
            return LegalErrors.CaseClosed(Number);
        }

        var type = LegalErrors.Clean(caseType, 50, out var a);
        var where = LegalErrors.Clean(forum, 200, out var b);
        var reference = LegalErrors.Clean(courtReference, 100, out var c);
        var opposing = LegalErrors.Clean(opposingParty, 200, out var d);
        var lawyer = LegalErrors.Clean(counsel, 200, out var e);
        if (!LegalErrors.Required(title, 200) || !(a && b && c && d && e))
        {
            return LegalErrors.TextInvalid;
        }

        if (exposure is < 0 || (exposure is { } x && decimal.Round(x, 2) != x))
        {
            return LegalErrors.AmountInvalid;
        }

        (Title, CaseType, Forum, CourtReference, OpposingParty) = (title.Trim(), type, where, reference, opposing);
        (OurRole, Counsel, Exposure, OpenedOn) = (role, lawyer, exposure, openedOn);
        return Result.Success();
    }

    /// <summary>Records a hearing, filing or other step; <paramref name="nextActionOn"/> feeds the reminders.</summary>
    public Result AddEvent(DateOnly on, string description, DateOnly? nextActionOn, string? nextAction)
    {
        if (!IsOpen)
        {
            return LegalErrors.CaseClosed(Number);
        }

        var action = LegalErrors.Clean(nextAction, 500, out var ok);
        if (!LegalErrors.Required(description, 1000) || !ok)
        {
            return LegalErrors.TextInvalid;
        }

        if (nextActionOn < on)
        {
            return LegalErrors.DatesInvalid;
        }

        _events.Add(new CaseEvent(Id, on, description.Trim(), nextActionOn, action));
        return Result.Success();
    }

    public Result Close(DateOnly on, string outcome)
    {
        if (!IsOpen)
        {
            return LegalErrors.CaseClosed(Number);
        }

        if (!LegalErrors.Required(outcome, 1000))
        {
            return LegalErrors.TextInvalid;
        }

        if (on < OpenedOn)
        {
            return LegalErrors.DatesInvalid;
        }

        ClosedOn = on;
        Outcome = outcome.Trim();
        return Result.Success();
    }

    /// <summary>The next action date of the latest event, if any.</summary>
    public CaseEvent? NextAction => IsOpen ? _events.OrderByDescending(e => e.EventDate).ThenByDescending(e => e.CreatedAt).FirstOrDefault(e => e.NextActionOn is not null) : null;
}

public sealed class CaseEvent : AuditableEntity
{
    private CaseEvent() { } // EF Core

    internal CaseEvent(Guid caseId, DateOnly on, string description, DateOnly? nextActionOn, string? nextAction)
    {
        CaseId = caseId;
        EventDate = on;
        Description = description;
        NextActionOn = nextActionOn;
        NextAction = nextAction;
    }

    public Guid CaseId { get; private set; }

    public DateOnly EventDate { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public DateOnly? NextActionOn { get; private set; }

    public string? NextAction { get; private set; }
}

public enum ObligationFrequency
{
    OneOff,
    Monthly,
    Quarterly,
    HalfYearly,
    Annually,
}

/// <summary>A compliance obligation (regulatory return, licence renewal, filing). Completing a recurring one rolls the due date forward.</summary>
public sealed class Obligation : AuditableEntity
{
    private readonly List<ObligationCompletion> _completions = [];

    private Obligation() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? Authority { get; private set; }

    public string? Owner { get; private set; }

    public ObligationFrequency Frequency { get; private set; }

    /// <summary>Null once a one-off obligation is complete.</summary>
    public DateOnly? NextDueDate { get; private set; }

    public IReadOnlyList<ObligationCompletion> Completions => _completions;

    public static Result<Obligation> Create(string number, string title, string? authority, string? owner, ObligationFrequency frequency, DateOnly firstDue)
    {
        var obligation = new Obligation { Number = number, NextDueDate = firstDue };
        var done = obligation.Change(title, authority, owner, frequency, firstDue);
        return done.IsSuccess ? obligation : done.Error;
    }

    public Result Change(string title, string? authority, string? owner, ObligationFrequency frequency, DateOnly nextDue)
    {
        if (NextDueDate is null)
        {
            return LegalErrors.ObligationDone(Number);
        }

        var who = LegalErrors.Clean(authority, 200, out var a);
        var by = LegalErrors.Clean(owner, 100, out var b);
        if (!LegalErrors.Required(title, 200) || !(a && b))
        {
            return LegalErrors.TextInvalid;
        }

        (Title, Authority, Owner, Frequency, NextDueDate) = (title.Trim(), who, by, frequency, nextDue);
        return Result.Success();
    }

    public Result Complete(DateOnly on, string? note, string? evidenceReference)
    {
        if (NextDueDate is not { } due)
        {
            return LegalErrors.ObligationDone(Number);
        }

        var cleanNote = LegalErrors.Clean(note, 1000, out var a);
        var evidence = LegalErrors.Clean(evidenceReference, 100, out var b);
        if (!(a && b))
        {
            return LegalErrors.TextInvalid;
        }

        _completions.Add(new ObligationCompletion(Id, due, on, cleanNote, evidence));
        NextDueDate = Frequency switch
        {
            ObligationFrequency.Monthly => due.AddMonths(1),
            ObligationFrequency.Quarterly => due.AddMonths(3),
            ObligationFrequency.HalfYearly => due.AddMonths(6),
            ObligationFrequency.Annually => due.AddYears(1),
            _ => null,
        };
        return Result.Success();
    }
}

public sealed class ObligationCompletion : AuditableEntity
{
    private ObligationCompletion() { } // EF Core

    internal ObligationCompletion(Guid obligationId, DateOnly dueDate, DateOnly completedOn, string? note, string? evidenceReference)
    {
        ObligationId = obligationId;
        DueDate = dueDate;
        CompletedOn = completedOn;
        Note = note;
        EvidenceReference = evidenceReference;
    }

    public Guid ObligationId { get; private set; }

    public DateOnly DueDate { get; private set; }

    public DateOnly CompletedOn { get; private set; }

    public bool Late => CompletedOn > DueDate;

    public string? Note { get; private set; }

    /// <summary>e.g. an EDMS document number or the regulator's receipt number.</summary>
    public string? EvidenceReference { get; private set; }
}

/// <summary>A lawyer's invoice for a case or contract, booked as an AP bill (reference = this number; finance approves the bill).</summary>
public sealed class LegalFee : AuditableEntity
{
    private LegalFee() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid? CaseId { get; private set; }

    public Guid? ContractId { get; private set; }

    public string SupplierCode { get; private set; } = string.Empty;

    public string SupplierInvoiceNumber { get; private set; } = string.Empty;

    public DateOnly InvoiceDate { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string ExpenseAccountCode { get; private set; } = string.Empty;

    public string? TaxCode { get; private set; }

    public Guid BillId { get; private set; }

    public string BillNumber { get; private set; } = string.Empty;

    public decimal GrossTotal { get; private set; }

    public static Result<LegalFee> Create(
        string number, Guid? caseId, Guid? contractId, string supplierCode, string supplierInvoiceNumber, DateOnly invoiceDate, string description,
        decimal amount, string expenseAccount, string? taxCode)
    {
        if ((caseId is null) == (contractId is null))
        {
            return LegalErrors.FeeTargetRequired;
        }

        if (!LegalErrors.Required(supplierInvoiceNumber, 50) || !LegalErrors.Required(description, 200) || taxCode?.Trim().Length > 20)
        {
            return LegalErrors.TextInvalid;
        }

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
        {
            return LegalErrors.AmountInvalid;
        }

        return new LegalFee
        {
            Number = number, CaseId = caseId, ContractId = contractId, SupplierCode = supplierCode, SupplierInvoiceNumber = supplierInvoiceNumber.Trim(),
            InvoiceDate = invoiceDate, Description = description.Trim(), Amount = amount, ExpenseAccountCode = expenseAccount,
            TaxCode = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim().ToUpperInvariant(),
        };
    }

    public void LinkBill(Guid billId, string billNumber, decimal grossTotal)
    {
        BillId = billId;
        BillNumber = billNumber;
        GrossTotal = grossTotal;
    }
}
