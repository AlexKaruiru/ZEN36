using Xunit;
using Zen36.Modules.Identity.Domain;

namespace Zen36.UnitTests.Identity;

public sealed class MailTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);

    private static readonly byte[] Pdf = [.. "%PDF-1.7 x"u8];

    private static MailMessage Good() => MailMessage.Create("pay@lakeside.co.ke", "Invoice INV-1", "Attached.", "INV-1", "INV-1.pdf", Pdf, "ann@zen.co.ke", Now).Value;

    [Fact]
    public void Addresses_are_split_and_kept_once()
    {
        var m = MailMessage.Create(" a@x.com; b@x.com,A@x.com ", " Hi ", "Body", " ", "../In voice?.PDF", Pdf, "not an address", Now).Value;
        Assert.Equal(("a@x.com, b@x.com", "Hi", null, "In voice.pdf", null), (m.To, m.Subject, m.Reference, m.FileName, m.ReplyTo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ann")]
    [InlineData("ann@localhost")]
    [InlineData("Ann <ann@x.com>")]
    [InlineData("a@x.com, bad")]
    [InlineData("a@x.com\r\nBcc: b@x.com")]
    public void A_wrong_address_is_refused(string to) => Assert.True(MailMessage.Create(to, "S", "B", null, "f", Pdf, null, Now).IsFailure);

    [Fact]
    public void Only_a_pdf_with_a_subject_of_one_line_goes_out()
    {
        Assert.True(MailMessage.Create("a@x.com", "S\r\nBcc: b@x.com", "B", null, "f", Pdf, null, Now).IsFailure);
        Assert.True(MailMessage.Create("a@x.com", "S", " ", null, "f", Pdf, null, Now).IsFailure);
        Assert.True(MailMessage.Create("a@x.com", "S", "B", null, "f.pdf", [.. "MZ program"u8], null, Now).IsFailure);
        Assert.True(MailMessage.Create("a@x.com", "S", "B", null, "f.pdf", [], null, Now).IsFailure);
        Assert.True(MailMessage.Create("a@x.com", "S", "B", null, "f.pdf", [.. Pdf, .. new byte[MailMessage.MaxFile]], null, Now).IsFailure);
    }

    [Fact]
    public void It_waits_after_a_failure_and_a_refused_address_is_final()
    {
        var m = Good();
        m.MarkFailed("away", final: false, maxAttempts: 5, Now);
        Assert.Equal((MailStatus.Queued, Now.AddMinutes(1), "away"), (m.Status, m.NextAttemptAt, m.LastError));
        Assert.Equal(MailErrors.NotFailed, m.Retry(Now).Error);

        m.MarkFailed("refused", final: true, maxAttempts: 5, Now);
        Assert.Equal(MailStatus.Failed, m.Status);
        Assert.True(m.Retry(Now).IsSuccess);
        m.MarkSent(Now);
        Assert.Equal((MailStatus.Sent, Now, null), (m.Status, m.SentAt, m.LastError));
        Assert.True(m.Retry(Now).IsFailure);
    }
}
