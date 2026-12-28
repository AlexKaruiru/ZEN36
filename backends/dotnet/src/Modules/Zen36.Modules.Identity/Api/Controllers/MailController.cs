using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Api.Controllers;

public sealed class SendMailForm
{
    public string? To { get; set; }

    public string? Subject { get; set; }

    public string? Body { get; set; }

    public string? Reference { get; set; }

    public IFormFile? File { get; set; }
}

/// <summary>Papers sent by e-mail. Without core.mail.view a user sees only what they sent.</summary>
[Route("iam/mail")]
[RequirePermission("core.mail.send", MailService.SeeAll)]
public sealed class MailController(MailService mail) : IdentityControllerBase
{
    private const long Ceiling = MailMessage.MaxFile + (1024 * 1024);

    [HttpGet("setup")]
    public ActionResult<MailSetupDto> Setup() => Ok(mail.Setup());

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MailDto>>> List([FromQuery] string? reference, [FromQuery] int? take, CancellationToken cancellationToken) =>
        Ok(await mail.ListAsync(reference, take, cancellationToken));

    [RequirePermission("core.mail.send")]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(Ceiling)]
    [RequestFormLimits(MultipartBodyLengthLimit = Ceiling)]
    public async Task<ActionResult<MailDto>> Send([FromForm] SendMailForm form, CancellationToken cancellationToken)
    {
        using var file = new MemoryStream();
        if (form.File is not null)
        {
            await form.File.CopyToAsync(file, cancellationToken);
        }

        return Created(await mail.SendAsync(form.To, form.Subject, form.Body, form.Reference, form.File?.FileName, file.ToArray(), cancellationToken));
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var found = await mail.GetAsync(id, cancellationToken);
        return found switch
        {
            { IsSuccess: false } => ToProblem(found.Error),
            { Value.File: { } file } => File(file, "application/pdf", found.Value.FileName),
            _ => ToProblem(MailErrors.NotFound(id)), // a notice has none
        };
    }

    [RequirePermission("core.mail.send")]
    [HttpPost("{id:guid}/retry")]
    public async Task<ActionResult<MailDto>> Retry(Guid id, CancellationToken cancellationToken) => Respond(await mail.RetryAsync(id, cancellationToken));
}
