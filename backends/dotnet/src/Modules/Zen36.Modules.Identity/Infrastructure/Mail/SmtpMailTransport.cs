using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;
using Zen36.Modules.Identity.Application.Interfaces;
using MailMessage = Zen36.Modules.Identity.Domain.MailMessage;

namespace Zen36.Modules.Identity.Infrastructure.Mail;

internal sealed class SmtpMailTransport(IOptionsMonitor<MailOptions> options) : IMailTransport
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    public async Task SendAsync(MailMessage message, string? fromName, CancellationToken cancellationToken)
    {
        var o = options.CurrentValue;
        using var mail = new System.Net.Mail.MailMessage
        {
            From = new MailAddress(o.From, fromName, Encoding.UTF8), Subject = message.Subject, SubjectEncoding = Encoding.UTF8, Body = message.Body, BodyEncoding = Encoding.UTF8,
        };
        foreach (var to in message.To.Split(", "))
        {
            mail.To.Add(new MailAddress(to));
        }

        if (message.ReplyTo is { } replyTo)
        {
            mail.ReplyToList.Add(new MailAddress(replyTo));
        }

        if (message.File is { } file)
        {
            var attachment = new Attachment(new MemoryStream(file), message.FileName, "application/pdf");
            attachment.ContentDisposition!.FileName = message.FileName; // some mail programs only look here
            mail.Attachments.Add(attachment);
        }

        using var client = new SmtpClient();
        if (o.KeepsBack(message.To.Split(", ")))
        {
            if (!o.HasFolder)
            {
                throw new MailRefusedException("This installation only sends to the addresses in Mail:OnlyTo.", new InvalidOperationException("Mail:PickupFolder is empty."));
            }

            Directory.CreateDirectory(o.PickupFolder);
            (client.DeliveryMethod, client.PickupDirectoryLocation) = (SmtpDeliveryMethod.SpecifiedPickupDirectory, o.PickupFolder);
        }
        else
        {
            (client.Host, client.Port, client.EnableSsl) = (o.Host, o.Port, o.UseTls);
            client.Credentials = string.IsNullOrEmpty(o.User) ? null : new NetworkCredential(o.User, o.Password);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Patience);
        try
        {
            await client.SendMailAsync(mail, timeout.Token);
        }
        catch (SmtpFailedRecipientException e)
        {
            // The others got it already: trying again by itself would send it to them twice.
            throw new MailRefusedException($"The mail server refused {e.FailedRecipient}: {e.Message}", e);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The mail server did not answer within a minute.");
        }
    }
}
