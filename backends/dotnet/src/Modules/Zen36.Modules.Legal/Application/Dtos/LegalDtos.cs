using Zen36.Modules.Legal.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Legal.Application.Dtos;

public sealed record ApprovalDecisionRequest(string? Remarks);

/// <summary>What the forms offer, for users who may see neither the ledger nor the user list. FeesAccountCode: booked to when a fee names none.</summary>
public sealed record LegalChoicesDto(
    IReadOnlyList<LegalChoiceDto> People, IReadOnlyList<LegalChoiceDto> Suppliers, IReadOnlyList<LegalChoiceDto> ExpenseAccounts, IReadOnlyList<LegalChoiceDto> TaxCodes,
    string? FeesAccountCode, string CurrencyCode);

public sealed record LegalChoiceDto(string Code, string Name);

/// <summary>Also corrects a contract that still waits for approval.</summary>
public sealed record CreateContractRequest(
    string Title, string Counterparty, string? ContractType, string? Owner, decimal? Value, string? CurrencyCode, DateOnly StartDate, DateOnly? EndDate,
    int NoticeDays, bool AutoRenew, int? RenewalTermMonths);

/// <summary>NewEndDate null: extend by the contract's renewal term.</summary>
public sealed record RenewContractRequest(DateOnly? NewEndDate, string? Note);

public sealed record TerminateContractRequest(DateOnly TerminatedOn, string Reason);

public sealed record ContractRenewalDto(DateOnly PreviousEndDate, DateOnly NewEndDate, string? Note, string CreatedBy, DateTimeOffset CreatedAt);

public sealed record ContractDto(
    Guid Id, string Number, string Title, string Counterparty, string? ContractType, string? Owner, decimal? Value, string? CurrencyCode, DateOnly StartDate,
    DateOnly? EndDate, int NoticeDays, DateOnly? NoticeDate, bool AutoRenew, int? RenewalTermMonths, ContractState State, DateOnly? TerminatedOn,
    string? TerminationReason, ApprovalStatus Status, string CreatedBy, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, IReadOnlyList<ContractRenewalDto> Renewals);

/// <summary>Also replaces the details of an open case.</summary>
public sealed record CreateCaseRequest(
    string Title, string? CaseType, string? Forum, string? CourtReference, string? OpposingParty, CaseRole OurRole, string? Counsel, decimal? Exposure, DateOnly OpenedOn);

public sealed record AddCaseEventRequest(DateOnly EventDate, string Description, DateOnly? NextActionOn, string? NextAction);

public sealed record CloseCaseRequest(DateOnly ClosedOn, string Outcome);

public sealed record CaseEventDto(DateOnly EventDate, string Description, DateOnly? NextActionOn, string? NextAction, string CreatedBy);

public sealed record CaseDto(
    Guid Id, string Number, string Title, string? CaseType, string? Forum, string? CourtReference, string? OpposingParty, CaseRole OurRole, string? Counsel,
    decimal? Exposure, DateOnly OpenedOn, DateOnly? ClosedOn, string? Outcome, decimal FeesTotal, IReadOnlyList<CaseEventDto> Events);

public sealed record CreateObligationRequest(string Title, string? Authority, string? Owner, ObligationFrequency Frequency, DateOnly FirstDueDate);

public sealed record UpdateObligationRequest(string Title, string? Authority, string? Owner, ObligationFrequency Frequency, DateOnly NextDueDate);

public sealed record CompleteObligationRequest(DateOnly CompletedOn, string? Note, string? EvidenceReference);

public sealed record ObligationCompletionDto(DateOnly DueDate, DateOnly CompletedOn, bool Late, string? Note, string? EvidenceReference, string CreatedBy);

public sealed record ObligationDto(
    Guid Id, string Number, string Title, string? Authority, string? Owner, ObligationFrequency Frequency, DateOnly? NextDueDate,
    IReadOnlyList<ObligationCompletionDto> Completions);

public sealed record CreateLegalFeeRequest(
    Guid? CaseId, Guid? ContractId, string SupplierCode, string SupplierInvoiceNumber, DateOnly InvoiceDate, string Description, decimal Amount,
    string? ExpenseAccountCode, string? TaxCode);

public sealed record LegalFeeDto(
    Guid Id, string Number, Guid? CaseId, Guid? ContractId, string SupplierCode, string SupplierInvoiceNumber, DateOnly InvoiceDate, string Description,
    decimal Amount, string ExpenseAccountCode, string? TaxCode, Guid BillId, string BillNumber, decimal GrossTotal);

public enum ReminderKind
{
    ContractNotice,
    Obligation,
    CaseAction,
}

public sealed record ReminderDto(ReminderKind Kind, Guid Id, string Number, string Title, DateOnly DueDate, bool Overdue, string? Detail);

internal static class LegalMappings
{
    public static ContractDto ToDto(this LegalContract c, DateOnly today) => new(
        c.Id, c.Number, c.Title, c.Counterparty, c.ContractType, c.Owner, c.Value, c.CurrencyCode, c.StartDate, c.EndDate, c.NoticeDays, c.NoticeDate, c.AutoRenew,
        c.RenewalTermMonths, c.StateOn(today), c.TerminatedOn, c.TerminationReason, c.Status, c.Maker ?? c.CreatedBy, c.VerifiedBy, c.VerifiedAt, c.VerifierRemarks,
        c.Renewals.OrderBy(r => r.NewEndDate).Select(r => new ContractRenewalDto(r.PreviousEndDate, r.NewEndDate, r.Note, r.CreatedBy, r.CreatedAt)).ToList());

    public static CaseDto ToDto(this LegalCase c, decimal feesTotal) => new(
        c.Id, c.Number, c.Title, c.CaseType, c.Forum, c.CourtReference, c.OpposingParty, c.OurRole, c.Counsel, c.Exposure, c.OpenedOn, c.ClosedOn, c.Outcome, feesTotal,
        c.Events.OrderBy(e => e.EventDate).Select(e => new CaseEventDto(e.EventDate, e.Description, e.NextActionOn, e.NextAction, e.CreatedBy)).ToList());

    public static ObligationDto ToDto(this Obligation o) => new(
        o.Id, o.Number, o.Title, o.Authority, o.Owner, o.Frequency, o.NextDueDate,
        o.Completions.OrderBy(x => x.DueDate).Select(x => new ObligationCompletionDto(x.DueDate, x.CompletedOn, x.Late, x.Note, x.EvidenceReference, x.CreatedBy)).ToList());

    public static LegalFeeDto ToDto(this LegalFee f) => new(
        f.Id, f.Number, f.CaseId, f.ContractId, f.SupplierCode, f.SupplierInvoiceNumber, f.InvoiceDate, f.Description, f.Amount, f.ExpenseAccountCode, f.TaxCode,
        f.BillId, f.BillNumber, f.GrossTotal);
}
