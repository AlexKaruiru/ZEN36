using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// CRM, documents and legal through the API on PostgreSQL: lead → account + opportunity, pipeline, win; tickets with
/// comments, resolve, reopen, close; document upload, versions, download, links, legal hold and archive; contracts with
/// approval, renewal and termination, cases with events, obligations, legal fees that become AP bills; and the SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class CrmEdmsLegalApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Maker => As("maker");

    private HttpClient Checker => As("checker");

    private HttpClient As(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, params HttpStatusCode[] status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status.Contains(response.StatusCode), $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<bool> SqlRefused(string sql)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    [Fact]
    public async Task Lead_becomes_a_won_deal_and_a_ticket_runs_its_course()
    {
        var m = Maker;
        var lead = await Expect(await m.PostAsJsonAsync("/api/v1/crm/leads", new
        {
            fullName = "Jane Wambui", company = "Lakeside Hotel", email = "jane@lakeside.test", phone = "+254700000001", source = "Website", owner = "maker", estimatedValue = (decimal?)500_000m,
        }, Ct), HttpStatusCode.Created);
        var leadId = lead.GetProperty("id").GetGuid();
        await Expect(await m.PostAsync($"/api/v1/crm/leads/{leadId}/qualify", null, Ct), HttpStatusCode.OK);
        var converted = await Expect(await m.PostAsJsonAsync($"/api/v1/crm/leads/{leadId}/convert", new
        {
            accountId = (Guid?)null, opportunityTitle = "Hotel ERP rollout", amount = (decimal?)480_000m, currencyCode = "KES", expectedClose = (string?)"2027-02-28",
        }, Ct), HttpStatusCode.OK);
        Assert.Equal("Converted", converted.GetProperty("status").GetString());
        var accountId = converted.GetProperty("accountId").GetGuid();
        var oppId = converted.GetProperty("opportunityId").GetGuid();
        var account = await Expect(await m.PutAsJsonAsync($"/api/v1/crm/accounts/{accountId}", new { name = "Lakeside Hotel Ltd", industry = "Hospitality" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Hospitality", account.GetProperty("industry").GetString());
        await Expect(await m.PostAsJsonAsync("/api/v1/crm/accounts", new { name = "Other Ltd" }, Ct), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict, (await m.PutAsJsonAsync($"/api/v1/crm/accounts/{accountId}", new { name = "OTHER LTD" }, Ct)).StatusCode);
        var contactId = converted.GetProperty("contactId").GetGuid();
        await Expect(await m.PutAsJsonAsync($"/api/v1/crm/contacts/{contactId}", new { fullName = "Jane W. Wambui", jobTitle = "Owner" }, Ct), HttpStatusCode.OK);
        var opp = await Expect(await m.PutAsJsonAsync($"/api/v1/crm/opportunities/{oppId}", new { title = "Hotel ERP", amount = 480_000m, currencyCode = "KES", owner = "maker" }, Ct), HttpStatusCode.OK);
        Assert.Equal(("Lakeside Hotel Ltd", 25), (opp.GetProperty("accountName").GetString(), opp.GetProperty("probability").GetInt32()));
        Assert.False((await m.PostAsJsonAsync($"/api/v1/crm/leads/{leadId}/disqualify", new { reason = "too late" }, Ct)).IsSuccessStatusCode);

        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/opportunities/{oppId}/stage", new { stage = "Proposal", probability = (int?)60, note = "Sent proposal" }, Ct), HttpStatusCode.OK);
        var pipeline = await Expect(await m.GetAsync("/api/v1/crm/opportunities/pipeline", Ct), HttpStatusCode.OK);

        var proposal = pipeline.EnumerateArray().Single(r => r.GetProperty("stage").GetString() == "Proposal");
        Assert.Equal(288_000m, proposal.GetProperty("weightedAmount").GetDecimal());
        var won = await Expect(await m.PostAsJsonAsync($"/api/v1/crm/opportunities/{oppId}/win", new { note = "Signed" }, Ct), HttpStatusCode.OK);
        Assert.Equal(("Won", 2), (won.GetProperty("stage").GetString(), won.GetProperty("history").GetArrayLength()));
        Assert.False((await m.PostAsJsonAsync($"/api/v1/crm/opportunities/{oppId}/lose", new { reason = "changed mind" }, Ct)).IsSuccessStatusCode);

        var activity = await Expect(await m.PostAsJsonAsync("/api/v1/crm/activities", new
        {
            kind = "Meeting", subject = "Kick-off", notes = (string?)null, dueOn = (string?)"2027-01-10", assignedTo = "maker", leadId = (Guid?)null, accountId = (Guid?)null, opportunityId = (Guid?)oppId,
        }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/activities/{activity.GetProperty("id").GetGuid()}/complete", new { doneOn = (string?)null, outcome = "Plan agreed" }, Ct), HttpStatusCode.OK);

        var ticket = await Expect(await m.PostAsJsonAsync("/api/v1/crm/tickets", new
        {
            accountId = (Guid?)accountId, contactId = (Guid?)contactId, subject = "Cannot print invoices", description = "Printer error", category = "Support", priority = "High", assignedTo = (string?)null,
        }, Ct), HttpStatusCode.Created);
        var ticketId = ticket.GetProperty("id").GetGuid();
        Assert.Equal(("Lakeside Hotel Ltd", "Jane W. Wambui"), (ticket.GetProperty("accountName").GetString(), ticket.GetProperty("contactName").GetString()));
        var opened = ticket.GetProperty("openedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.FromHours(8), ticket.GetProperty("dueAt").GetDateTimeOffset() - opened); // High = 8 hours
        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/tickets/{ticketId}/assign", new { assignedTo = "support.agent" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/tickets/{ticketId}/comments", new { body = "Driver reinstalled", isInternal = true }, Ct), HttpStatusCode.OK, HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/tickets/{ticketId}/resolve", new { resolution = "Driver fixed" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/tickets/{ticketId}/reopen", new { reason = "Still failing" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync($"/api/v1/crm/tickets/{ticketId}/resolve", new { resolution = "New toner" }, Ct), HttpStatusCode.OK);
        var closed = await Expect(await m.PostAsync($"/api/v1/crm/tickets/{ticketId}/close", null, Ct), HttpStatusCode.OK);
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        Assert.False((await m.PostAsJsonAsync($"/api/v1/crm/tickets/{ticketId}/comments", new { body = "late", isInternal = false }, Ct)).IsSuccessStatusCode);

        Assert.True(await SqlRefused($"UPDATE crm.leads SET full_name = 'X' WHERE id = '{leadId}'"));
        Assert.True(await SqlRefused($"UPDATE crm.opportunities SET amount = 1 WHERE id = '{oppId}'"));
        Assert.True(await SqlRefused($"UPDATE crm.tickets SET subject = 'X' WHERE id = '{ticketId}'"));
        Assert.True(await SqlRefused("UPDATE crm.ticket_comments SET body = 'X'"));
        Assert.True(await SqlRefused("DELETE FROM crm.opportunity_stage_changes"));
        Assert.True(await SqlRefused("DELETE FROM crm.accounts"));
    }

    private static MultipartFormDataContent File(string name, string text, string title)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "File", name);
        form.Add(new StringContent(title), "Title");
        return form;
    }

    [Fact]
    public async Task Documents_keep_versions_and_respect_legal_hold()
    {
        var m = Maker;
        var folder = await Expect(await m.PostAsJsonAsync("/api/v1/edms/folders", new { name = "Contracts", parentId = (Guid?)null }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        var upload = File("lease.txt", "Lease version one", "Office lease");
        upload.Add(new StringContent(folder.GetProperty("id").GetGuid().ToString()), "FolderId");
        upload.Add(new StringContent("Lease"), "Category");
        upload.Add(new StringContent("Signed"), "Tags");
        upload.Add(new StringContent("legal"), "Module");
        upload.Add(new StringContent("legal.contract"), "RecordType");
        upload.Add(new StringContent("c-1"), "RecordId");
        var doc = await Expect(await m.PostAsync("/api/v1/edms/documents", upload, Ct), HttpStatusCode.Created);
        var id = doc.GetProperty("id").GetGuid();
        Assert.Equal(1, doc.GetProperty("currentVersion").GetInt32());
        Assert.Equal("c-1", doc.GetProperty("links")[0].GetProperty("recordId").GetString());

        Assert.False((await m.PostAsync("/api/v1/edms/documents", File("run.exe", "MZ", "Program"), Ct)).IsSuccessStatusCode); // blocked extension

        var v2 = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes("Lease version two, signed"));
        bytes.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        v2.Add(bytes, "File", "lease-signed.txt");
        v2.Add(new StringContent("Signed copy"), "Comment");
        var after = await Expect(await m.PostAsync($"/api/v1/edms/documents/{id}/versions", v2, Ct), HttpStatusCode.OK, HttpStatusCode.Created);
        Assert.Equal((2, 2), (after.GetProperty("currentVersion").GetInt32(), after.GetProperty("versions").GetArrayLength()));
        Assert.Equal("Lease version two, signed", await (await m.GetAsync($"/api/v1/edms/documents/{id}/content", Ct)).Content.ReadAsStringAsync(Ct));
        Assert.Equal("Lease version one", await (await m.GetAsync($"/api/v1/edms/documents/{id}/content?version=1", Ct)).Content.ReadAsStringAsync(Ct));

        var linked = await Expect(await m.PostAsJsonAsync($"/api/v1/edms/documents/{id}/links", new { module = "legal", recordType = "contract", recordId = "CON-000001" }, Ct), HttpStatusCode.OK, HttpStatusCode.Created);
        Assert.Equal(2, linked.GetProperty("links").GetArrayLength());
        var found = await Expect(await m.GetAsync("/api/v1/edms/documents?module=legal&recordType=contract&recordId=CON-000001", Ct), HttpStatusCode.OK);
        Assert.Single(found.EnumerateArray());
        Assert.Single((await Expect(await m.GetAsync("/api/v1/edms/documents?tag=SIGNED", Ct), HttpStatusCode.OK)).EnumerateArray());
        Assert.Empty((await Expect(await m.GetAsync("/api/v1/edms/documents?tag=sign", Ct), HttpStatusCode.OK)).EnumerateArray());

        await Expect(await m.PostAsJsonAsync($"/api/v1/edms/documents/{id}/legal-hold", new { hold = true }, Ct), HttpStatusCode.OK);
        Assert.False((await m.PostAsync($"/api/v1/edms/documents/{id}/archive", null, Ct)).IsSuccessStatusCode); // held
        await Expect(await m.PostAsJsonAsync($"/api/v1/edms/documents/{id}/retention", new { retainUntil = "2033-12-31" }, Ct), HttpStatusCode.OK);
        Assert.False((await m.PostAsJsonAsync($"/api/v1/edms/documents/{id}/retention", new { retainUntil = "2030-01-01" }, Ct)).IsSuccessStatusCode); // only grows
        await Expect(await m.PostAsJsonAsync($"/api/v1/edms/documents/{id}/legal-hold", new { hold = false }, Ct), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await m.PostAsync($"/api/v1/edms/documents/{id}/archive", null, Ct)).StatusCode); // retained to 2033

        var memo = await Expect(await m.PostAsync("/api/v1/edms/documents", File("memo.txt", "Old memo", "Old memo"), Ct), HttpStatusCode.Created);
        var memoId = memo.GetProperty("id").GetGuid();
        await Expect(await m.PostAsync($"/api/v1/edms/documents/{memoId}/archive", null, Ct), HttpStatusCode.OK);
        Assert.Empty((await Expect(await m.GetAsync("/api/v1/edms/documents?text=memo", Ct), HttpStatusCode.OK)).EnumerateArray());
        Assert.Single((await Expect(await m.GetAsync("/api/v1/edms/documents?text=memo&includeArchived=true", Ct), HttpStatusCode.OK)).EnumerateArray());
        Assert.True(await SqlRefused($"UPDATE edms.documents SET archived_at = NULL WHERE id = '{memoId}'"));

        Assert.True(await SqlRefused($"UPDATE edms.documents SET retain_until = '2027-01-01' WHERE id = '{id}'"));
        Assert.True(await SqlRefused("UPDATE edms.document_versions SET sha256 = 'x'"));
        Assert.True(await SqlRefused("DELETE FROM edms.documents"));
        Assert.True(await SqlRefused("DELETE FROM edms.document_versions"));
    }

    [Fact]
    public async Task Contracts_cases_obligations_and_legal_fees()
    {
        var m = Maker;
        foreach (var (code, type) in new[] { ("2100", "Liability"), ("6300", "Expense") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ap/suppliers", new
        {
            code = "ADV1", name = "Advocates LLP", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30, taxNumber = (string?)null,
        }, Ct), HttpStatusCode.Created);

        var contract = await Expect(await m.PostAsJsonAsync("/api/v1/legal/contracts", new
        {
            title = "Office lease", counterparty = "Lakeview Properties", contractType = "Lease", owner = "maker", value = (decimal?)1_200_000m, currencyCode = (string?)"KES",
            startDate = "2026-01-01", endDate = (string?)"2026-12-31", noticeDays = 90, autoRenew = true, renewalTermMonths = (int?)12,
        }, Ct), HttpStatusCode.Created);
        var contractId = contract.GetProperty("id").GetGuid();
        Assert.Equal(("PendingApproval", "2026-10-02"), (contract.GetProperty("state").GetString(), contract.GetProperty("noticeDate").GetString()));
        Assert.False((await m.PostAsJsonAsync($"/api/v1/legal/contracts/{contractId}/approve", new { remarks = "mine" }, Ct)).IsSuccessStatusCode);
        object Terms(string start, string end) => new { title = "Office lease", counterparty = "Lakeview Properties", startDate = start, endDate = end, noticeDays = 90, autoRenew = true, renewalTermMonths = 12 };
        // Waiting: every date may be corrected, also to an earlier one; whoever does may not approve.
        await Expect(await Checker.PutAsJsonAsync($"/api/v1/legal/contracts/{contractId}", Terms("2026-02-01", "2026-11-30"), Ct), HttpStatusCode.OK);
        Assert.False((await Checker.PostAsJsonAsync($"/api/v1/legal/contracts/{contractId}/approve", new { remarks = "mine" }, Ct)).IsSuccessStatusCode);
        var fixedAgain = await Expect(await m.PutAsJsonAsync($"/api/v1/legal/contracts/{contractId}", Terms("2026-01-01", "2026-12-31"), Ct), HttpStatusCode.OK);
        Assert.Equal("maker", fixedAgain.GetProperty("createdBy").GetString());
        var choices = await Expect(await m.GetAsync("/api/v1/legal/choices", Ct), HttpStatusCode.OK);
        Assert.Equal(("ADV1", "6300"), (choices.GetProperty("suppliers")[0].GetProperty("code").GetString(), choices.GetProperty("feesAccountCode").GetString()));
        await Expect(await Checker.PostAsJsonAsync($"/api/v1/legal/contracts/{contractId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        var renewed = await Expect(await m.PostAsJsonAsync($"/api/v1/legal/contracts/{contractId}/renew", new { newEndDate = (string?)null, note = "Another year" }, Ct), HttpStatusCode.OK);
        Assert.Equal("2027-12-31", renewed.GetProperty("endDate").GetString());
        Assert.False((await m.PostAsJsonAsync($"/api/v1/legal/contracts/{contractId}/renew", new { newEndDate = (string?)"2027-06-30", note = "Shorter" }, Ct)).IsSuccessStatusCode);
        var terminated = await Expect(await m.PostAsJsonAsync($"/api/v1/legal/contracts/{contractId}/terminate", new { terminatedOn = "2027-03-31", reason = "Moved office" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Terminated", terminated.GetProperty("state").GetString());

        var legalCase = await Expect(await m.PostAsJsonAsync("/api/v1/legal/cases", new
        {
            title = "Supplier dispute", caseType = "Commercial", forum = "High Court", courtReference = "HCCC 12/2026", opposingParty = "Acme", ourRole = "Defendant",
            counsel = "Advocates LLP", exposure = (decimal?)2_000_000m, openedOn = "2026-11-01",
        }, Ct), HttpStatusCode.Created);
        var caseId = legalCase.GetProperty("id").GetGuid();
        await Expect(await m.PostAsJsonAsync($"/api/v1/legal/cases/{caseId}/events", new
        {
            eventDate = "2026-11-20", description = "Mention", nextActionOn = (string?)"2027-01-15", nextAction = "Hearing",
        }, Ct), HttpStatusCode.OK, HttpStatusCode.Created);

        var fee = await Expect(await m.PostAsJsonAsync("/api/v1/legal/fees", new
        {
            caseId = (Guid?)caseId, contractId = (Guid?)null, supplierCode = "ADV1", supplierInvoiceNumber = "ADV-77", invoiceDate = "2026-12-01", description = "Defence fees",
            amount = 150_000m, expenseAccountCode = (string?)null, taxCode = (string?)null,
        }, Ct), HttpStatusCode.Created);
        Assert.Equal("6300", fee.GetProperty("expenseAccountCode").GetString());
        var bill = await Expect(await m.GetAsync($"/api/v1/ledger/ap/bills/{fee.GetProperty("billId").GetGuid()}", Ct), HttpStatusCode.OK);
        Assert.Equal((150_000m, "ADV-77"), (bill.GetProperty("grossTotal").GetDecimal(), bill.GetProperty("supplierInvoiceNumber").GetString()));
        Assert.Equal(150_000m, (await Expect(await m.GetAsync($"/api/v1/legal/cases/{caseId}", Ct), HttpStatusCode.OK)).GetProperty("feesTotal").GetDecimal());

        await Expect(await m.PostAsJsonAsync($"/api/v1/legal/cases/{caseId}/close", new { closedOn = "2026-12-20", outcome = "Settled" }, Ct), HttpStatusCode.OK);
        Assert.False((await m.PostAsJsonAsync($"/api/v1/legal/cases/{caseId}/events", new
        {
            eventDate = "2026-12-21", description = "After close", nextActionOn = (string?)null, nextAction = (string?)null,
        }, Ct)).IsSuccessStatusCode);

        var obligation = await Expect(await m.PostAsJsonAsync("/api/v1/legal/obligations", new
        {
            title = "File VAT return", authority = "KRA", owner = "maker", frequency = "Monthly", firstDueDate = "2026-11-20",
        }, Ct), HttpStatusCode.Created);
        var done = await Expect(await m.PostAsJsonAsync($"/api/v1/legal/obligations/{obligation.GetProperty("id").GetGuid()}/complete", new
        {
            completedOn = "2026-11-22", note = (string?)null, evidenceReference = "ACK-1122",
        }, Ct), HttpStatusCode.OK);
        Assert.Equal("2026-12-20", done.GetProperty("nextDueDate").GetString());
        Assert.True(done.GetProperty("completions")[0].GetProperty("late").GetBoolean());
        await Expect(await m.GetAsync("/api/v1/legal/reminders", Ct), HttpStatusCode.OK);

        Assert.True(await SqlRefused($"UPDATE legal.contracts SET start_date = '2020-01-01' WHERE id = '{contractId}'"));
        Assert.True(await SqlRefused($"UPDATE legal.contracts SET title = 'X' WHERE id = '{contractId}'"));
        Assert.True(await SqlRefused($"UPDATE legal.cases SET outcome = 'Won' WHERE id = '{caseId}'"));
        Assert.True(await SqlRefused("UPDATE legal.contract_renewals SET note = 'X'"));
        Assert.True(await SqlRefused("UPDATE legal.legal_fees SET amount = 1"));
        Assert.True(await SqlRefused("DELETE FROM legal.obligation_completions"));
        Assert.True(await SqlRefused("DELETE FROM legal.contracts"));
    }
}
