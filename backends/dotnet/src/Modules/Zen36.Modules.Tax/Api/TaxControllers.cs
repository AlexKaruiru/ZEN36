using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Tax.Application;
using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Tax.Api;

public abstract class TaxControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

/// <summary>Monthly obligations, the filing calendar, returns (prepare, file, pay) and withholding certificates.</summary>
[Route("tax")]
public sealed class TaxController(ITaxComplianceService tax) : TaxControllerBase
{
    [HttpGet("obligations")]
    [RequirePermission("tax.view")]
    public async Task<ActionResult<IReadOnlyList<ObligationDto>>> Obligations(CancellationToken ct) => Ok(await tax.ListObligationsAsync(ct));

    [HttpPost("obligations")]
    [RequirePermission("tax.manage")]
    public async Task<ActionResult<ObligationDto>> CreateObligation(CreateObligationRequest request, CancellationToken ct) => Created(await tax.CreateObligationAsync(request, ct));

    [HttpPut("obligations/{code}")]
    [RequirePermission("tax.manage")]
    public async Task<ActionResult<ObligationDto>> UpdateObligation(string code, UpdateObligationRequest request, CancellationToken ct) =>
        Respond(await tax.UpdateObligationAsync(code, request, ct));

    /// <summary>Adds the usual Kenyan monthly obligations that are missing; check the due days against KRA and adjust.</summary>
    [HttpPost("obligations/kenya-defaults")]
    [RequirePermission("tax.manage")]
    public async Task<ActionResult<IReadOnlyList<ObligationDto>>> KenyaDefaults(CancellationToken ct) => Ok(await tax.AddKenyaDefaultsAsync(ct));

    [HttpGet("calendar")]
    [RequirePermission("tax.view")]
    public async Task<ActionResult<IReadOnlyList<CalendarEntryDto>>> Calendar([FromQuery] int? year, CancellationToken ct) =>
        year is null or (>= 2000 and <= 2100) ? Ok(await tax.CalendarAsync(year ?? 0, ct)) : BadRequest("Year: 2000-2100, or leave it out for this year.");

    [HttpPost("returns")]
    [RequirePermission("tax.returns.prepare")]
    public async Task<ActionResult<TaxReturnDto>> Prepare(PrepareReturnRequest request, CancellationToken ct) => Respond(await tax.PrepareAsync(request, ct));

    [HttpGet("returns/{code}/{year:int}/{month:int}")]
    [RequirePermission("tax.view")]
    public async Task<ActionResult<TaxReturnDto>> Return(string code, int year, int month, CancellationToken ct) => Respond(await tax.GetReturnAsync(code, year, month, ct));

    [HttpPost("returns/{code}/{year:int}/{month:int}/file")]
    [RequirePermission("tax.returns.file")]
    public async Task<ActionResult<TaxReturnDto>> File(string code, int year, int month, FileReturnRequest request, CancellationToken ct) =>
        Respond(await tax.FileAsync(code, year, month, request, ct));

    [HttpPost("returns/{code}/{year:int}/{month:int}/pay")]
    [RequirePermission("tax.returns.file")]
    public async Task<ActionResult<TaxReturnDto>> Pay(string code, int year, int month, PayReturnRequest request, CancellationToken ct) =>
        Respond(await tax.PayAsync(code, year, month, request, ct));

    [HttpGet("certificates")]
    [RequirePermission("tax.view")]
    public async Task<ActionResult<IReadOnlyList<CertificateDto>>> Certificates([FromQuery] int year, [FromQuery] int month, [FromQuery] CertificateDirection? direction, CancellationToken ct) =>
        Ok(await tax.ListCertificatesAsync(year, month, direction, ct));

    [HttpPost("certificates")]
    [RequirePermission("tax.manage")]
    public async Task<ActionResult<CertificateDto>> AddCertificate(CreateCertificateRequest request, CancellationToken ct) => Created(await tax.AddCertificateAsync(request, ct));
}

/// <summary>Sales invoices to the tax authority's e-invoicing (KRA eTIMS).</summary>
[Route("tax/etims")]
public sealed class EtimsController(IEtimsService etims) : TaxControllerBase
{
    [HttpGet]
    [RequirePermission("tax.view")]
    public async Task<ActionResult<IReadOnlyList<EtimsDocumentDto>>> List([FromQuery] EtimsStatus? status, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await etims.ListAsync(status, from, to, ct));

    [HttpPost("queue")]
    [RequirePermission("tax.etims.send")]
    public async Task<ActionResult<EtimsQueueResultDto>> Queue(QueueEtimsRequest request, CancellationToken ct) => Respond(await etims.QueueAsync(request, ct));

    [HttpPost("send")]
    [RequirePermission("tax.etims.send")]
    public async Task<ActionResult<EtimsSendResultDto>> Send(CancellationToken ct) => Respond(await etims.SendAsync(ct));
}
