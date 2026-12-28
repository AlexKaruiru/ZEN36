using System.Reflection;
using System.Text.Json;
using Xunit;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Identity;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;

namespace Zen36.UnitTests.Modularity;

/// <summary>A new kind of record with approval must be told about, to people who can act on it, with words and a screen.</summary>
public sealed class NotificationTests
{
    private static readonly IReadOnlyList<Assembly> Assemblies =
    [
        .. typeof(NotificationTests).Assembly.GetReferencedAssemblies().Append(typeof(IdentityModule).Assembly.GetName()).DistinctBy(a => a.Name)
            .Where(a => a.Name!.StartsWith("Zen36.Modules.", StringComparison.Ordinal)).Select(Assembly.Load),
    ];

    private static readonly IReadOnlyList<IModule> Modules =
    [
        .. Assemblies.SelectMany(a => a.GetExportedTypes()).Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IModule).IsAssignableFrom(t))
            .Select(t => (IModule)Activator.CreateInstance(t)!),
    ];

    private static readonly IReadOnlyList<ApprovalNotice> Notices = [.. Modules.SelectMany(m => m.ApprovalNotices)];

    private static string ReadRepo(params string[] path)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "modules", "core.json")))
        {
            dir = dir.Parent;
        }

        return File.ReadAllText(Path.Combine([dir.FullName, .. path]));
    }

    [Fact]
    public void Every_kind_of_record_with_approval_is_told_about_once()
    {
        var kinds = Assemblies.SelectMany(a => a.GetExportedTypes()).Where(t => !t.IsAbstract && typeof(ApprovableEntity).IsAssignableFrom(t));
        Assert.Equal(kinds.Select(t => t.Name).Order(StringComparer.Ordinal), Notices.Select(n => n.Entity.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Its_permission_and_its_screen_exist()
    {
        var permissions = Modules.SelectMany(m => m.Permissions).ToHashSet();
        Assert.Equal([], Notices.Select(n => n.Permission).Where(p => !permissions.Contains(p)));
        var screens = ReadRepo("frontend", "src", "lib", "screens.ts");
        Assert.Equal([], Notices.Select(n => n.Path).Where(p => !screens.Contains($"path: \"{p}\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void Each_has_its_words_on_the_screen_and_in_the_mail()
    {
        using var words = JsonDocument.Parse(ReadRepo("frontend", "src", "lib", "i18n", "en.json"));
        var records = Modules.SelectMany(m => m.Settings).Select(s => s.Key.Split(':')).Where(k => k is ["Approvals", "Modules", _, "Records", _]).Select(k => $"{k[2]}.{k[4]}").ToList();
        Assert.Equal(records.Order(StringComparer.Ordinal), NotificationText.Records.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([], records.Select(r => "notification.record." + r).Concat(NotificationText.Reminders.Keys.Select(r => "notification.reminder." + r))
            .Concat(NotificationText.Tickets.Keys.Select(k => "notification." + k))
            .Where(k => !words.RootElement.TryGetProperty(k, out _)));
    }

    [Fact]
    public void The_mail_says_what_happened()
    {
        var now = DateTimeOffset.UnixEpoch;
        Notification New(string kind, string? record, string? remarks = null, DateOnly? due = null) =>
            new("ann", "k", NotificationCategory.Approvals, kind, record, "INV-1", "/x", now) { Actor = "bob", Remarks = remarks, Due = due, Name = due is null ? null : "VAT" };
        Assert.Equal("Invoice INV-1 from bob waits for your approval", NotificationText.Of(New("waiting", "fin.ar_invoice")));
        Assert.Equal("Invoice INV-1 is rejected by bob: wrong price", NotificationText.Of(New("rejected", "fin.ar_invoice", "wrong price")));
        Assert.Equal("Ticket INV-1 is late: ", NotificationText.Of(New("ticket.escalated", null)));
        Assert.Equal("Tax return INV-1 VAT, due 20 Jan 2027", NotificationText.Of(New("tax.return", null, null, new(2027, 1, 20))));
    }

    [Theory]
    [InlineData("", "", "a@x.com", false)]
    [InlineData("mail", "", "a@x.com", true)] // a folder only: nothing leaves
    [InlineData("mail", "me@x.com, you@x.com", "ME@x.com", false)]
    [InlineData("mail", "me@x.com", "a@x.com", true)]
    [InlineData("", "me@x.com", "a@x.com", true)]
    [InlineData("mail", "me@x.com", "me@x.com, a@x.com", true)] // one stranger is enough
    public void A_trial_only_writes_to_the_addresses_on_its_list(string folder, string onlyTo, string to, bool kept) =>
        Assert.Equal(kept, new MailOptions { PickupFolder = folder, OnlyTo = onlyTo }.KeepsBack(to.Split(", ")));
}
