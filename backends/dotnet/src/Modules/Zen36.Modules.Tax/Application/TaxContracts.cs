using System.Linq.Expressions;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Tax.Application;

public interface ITaxRepository
{
    Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    void Add<T>(T entity)
        where T : Entity;
}

public interface ITaxUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key clash (nothing saved).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>The tax authority's e-invoicing system (KRA eTIMS OSCU/VSCU in Kenya). Mode Off or Simulate today.</summary>
public interface IEtimsGateway
{
    bool Enabled { get; }

    /// <summary>For testing: control numbers are made up and nothing reaches the tax authority.</summary>
    bool Simulated { get; }

    Task<Result<EtimsReceipt>> SendAsync(EtimsInvoice invoice, CancellationToken cancellationToken);
}

public sealed record EtimsInvoiceLine(string Description, string? TaxCode, decimal TaxRate, decimal Net, decimal Tax);

public sealed record EtimsInvoice(string SellerPin, string Number, DateOnly Date, string CustomerName, string? CustomerPin, IReadOnlyList<EtimsInvoiceLine> Lines);

public sealed record EtimsReceipt(string ControlNumber, string? Signature);

public sealed record CreateObligationRequest(string Code, string Name, ObligationKind Kind, int DueDay, DateOnly? StartsOn = null);

public sealed record UpdateObligationRequest(string Name, int DueDay, bool IsActive, DateOnly? StartsOn = null);

public sealed record ObligationDto(string Code, string Name, ObligationKind Kind, int DueDay, bool IsActive, DateOnly? StartsOn);

public sealed record CalendarEntryDto(string ObligationCode, string Name, string Period, DateOnly DueDate, string Status, decimal? Payable, string? AcknowledgementNo);

/// <summary>Null: payroll has nothing for that tax and month.</summary>
public sealed record PayrollAmountDto(decimal? Amount);

/// <param name="Amount">Manual obligations only; left out, it is what payroll owes for that tax (PAYE, NSSF, SHIF, housing levy, NITA).</param>
public sealed record PrepareReturnRequest(string ObligationCode, int Year, int Month, decimal? Amount = null);

public sealed record FileReturnRequest(string AcknowledgementNo);

public sealed record PayReturnRequest(string PaymentReference, DateOnly PaidOn);

/// <param name="Changed">The ledger or certificates now give other figures than this return has.</param>
public sealed record TaxReturnDto(
    string ObligationCode,
    string Name,
    ObligationKind Kind,
    DateOnly DueDate,
    bool Changed,
    string Period,
    ReturnStatus Status,
    decimal TaxableSales,
    decimal ZeroRatedSales,
    decimal ExemptSales,
    decimal OutputTax,
    decimal TaxablePurchases,
    decimal InputTax,
    decimal WithholdingCredits,
    decimal CreditBroughtForward,
    decimal Payable,
    decimal CreditCarriedForward,
    string? AcknowledgementNo,
    DateTimeOffset? FiledAt,
    string? FiledBy,
    string? PaymentReference,
    DateOnly? PaidOn,
    IReadOnlyList<string> Warnings);

/// <summary>One invoice or bill of a VAT return, by tax code.</summary>
public sealed record ReturnDocumentDto(TaxDocumentKind Kind, string Number, string? PartyInvoiceNumber, DateOnly Date, string PartyName, string? PartyPin, string TaxCode, decimal TaxRate,
    decimal Net, decimal Tax);

public sealed record CreateCertificateRequest(
    CertificateDirection Direction,
    WithholdingKind Kind,
    string CertificateNo,
    DateOnly Date,
    string PartyPin,
    string PartyName,
    string? InvoiceNumber,
    decimal GrossAmount,
    decimal TaxWithheld);

public sealed record VoidCertificateRequest(string Reason);

public sealed record CertificateDto(
    Guid Id,
    CertificateDirection Direction,
    WithholdingKind Kind,
    string CertificateNo,
    DateOnly Date,
    string PartyPin,
    string PartyName,
    string? InvoiceNumber,
    decimal GrossAmount,
    decimal TaxWithheld,
    string? VoidedBy,
    DateTimeOffset? VoidedAt,
    string? VoidReason);

/// <summary>How eTIMS sending is set up (Tax section of appsettings).</summary>
public sealed record EtimsSetupDto(bool Enabled, bool Simulated, string? Pin, int MaxAttempts);

public sealed record EtimsRetryResultDto(int Retried);

public sealed record QueueEtimsRequest(DateOnly From, DateOnly To);

public sealed record EtimsQueueResultDto(int Queued, int AlreadyQueued);

public sealed record EtimsSendResultDto(int Sent, int Failed, IReadOnlyList<string> Errors);

public sealed record EtimsDocumentDto(string DocumentNumber, DateOnly Date, string CustomerName, string? CustomerPin, decimal Net, decimal Tax, EtimsStatus Status,
    int Attempts, string? LastError, string? ControlNumber, DateTimeOffset? SentAt);

public interface ITaxComplianceService
{
    Task<IReadOnlyList<ObligationDto>> ListObligationsAsync(CancellationToken cancellationToken);

    Task<Result<ObligationDto>> CreateObligationAsync(CreateObligationRequest request, CancellationToken cancellationToken);

    Task<Result<ObligationDto>> UpdateObligationAsync(string code, UpdateObligationRequest request, CancellationToken cancellationToken);

    /// <summary>Adds the usual Kenyan monthly obligations that are missing (VAT, PAYE, NSSF, SHIF, housing levy, WHT, WH VAT, turnover tax).</summary>
    Task<IReadOnlyList<ObligationDto>> AddKenyaDefaultsAsync(DateOnly? startsOn, CancellationToken cancellationToken);

    Task<IReadOnlyList<CalendarEntryDto>> CalendarAsync(int year, CancellationToken cancellationToken);

    /// <summary>The returns prepared, filed and paid for the months of a year, newest month first.</summary>
    Task<IReadOnlyList<TaxReturnDto>> ListReturnsAsync(int year, CancellationToken cancellationToken);

    /// <summary>The posted invoices and bills behind a VAT return; empty for the other kinds.</summary>
    Task<Result<IReadOnlyList<ReturnDocumentDto>>> ListReturnDocumentsAsync(string obligationCode, int year, int month, CancellationToken cancellationToken);

    /// <summary>What payroll owes for a tax that is entered by hand, to start from.</summary>
    Task<Result<PayrollAmountDto>> PayrollAmountAsync(string obligationCode, int year, int month, CancellationToken cancellationToken);

    Task<Result<TaxReturnDto>> PrepareAsync(PrepareReturnRequest request, CancellationToken cancellationToken);

    Task<Result<TaxReturnDto>> GetReturnAsync(string obligationCode, int year, int month, CancellationToken cancellationToken);

    Task<Result<TaxReturnDto>> FileAsync(string obligationCode, int year, int month, FileReturnRequest request, CancellationToken cancellationToken);

    Task<Result<TaxReturnDto>> PayAsync(string obligationCode, int year, int month, PayReturnRequest request, CancellationToken cancellationToken);

    Task<Result<CertificateDto>> AddCertificateAsync(CreateCertificateRequest request, CancellationToken cancellationToken);

    Task<Result<CertificateDto>> VoidCertificateAsync(Guid id, VoidCertificateRequest request, CancellationToken cancellationToken);

    /// <summary>Of a month, or of the whole year without one; voided ones too.</summary>
    Task<IReadOnlyList<CertificateDto>> ListCertificatesAsync(int year, int? month, CertificateDirection? direction, CancellationToken cancellationToken);
}

public interface IEtimsService
{
    EtimsSetupDto Setup();

    /// <summary>Gives documents that failed as often as allowed a fresh set of attempts.</summary>
    Task<EtimsRetryResultDto> RetryAsync(CancellationToken cancellationToken);

    /// <summary>Queues posted sales invoices dated from..to that are not queued yet.</summary>
    Task<Result<EtimsQueueResultDto>> QueueAsync(QueueEtimsRequest request, CancellationToken cancellationToken);

    /// <summary>Sends pending and failed documents (below the attempt limit), oldest first, up to 200 a run.</summary>
    Task<Result<EtimsSendResultDto>> SendAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<EtimsDocumentDto>> ListAsync(EtimsStatus? status, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}
