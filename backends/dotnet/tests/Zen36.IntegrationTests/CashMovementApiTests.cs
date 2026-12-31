using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Pos.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Cash to the safe, change from it and milk for the tea: what the drawer should hold, and the one journal of the shift.</summary>
[Trait("Category", "Integration")]
public sealed class CashMovementApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(HttpMethod method, string path, object? body, HttpStatusCode status = HttpStatusCode.OK, string? error = null)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "maker");
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status == response.StatusCode, $"{path}: {(int)response.StatusCode} {text}");
        var json = JsonDocument.Parse(text).RootElement.Clone();
        if (error is not null)
        {
            Assert.Equal(error, json.GetProperty("code").GetString());
        }

        return json;
    }

    private Task<JsonElement> Created(string path, object body) => Send(HttpMethod.Post, path, body, HttpStatusCode.Created);

    private static object Reason(string code, string direction, string account, decimal? limit = null) => new { code, name = $"Reason {code}", direction, accountCode = account, limit };

    private static object Cash(string reference, string reason, decimal amount) => new { clientReference = reference, reasonCode = reason, amount, note = "Slip 7" };

    [Fact]
    public async Task Cash_moved_changes_what_the_drawer_should_hold_and_is_booked_with_the_shift()
    {
        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1015", "Asset"), ("5300", "Expense") })
        {
            await Created("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Created("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Created("inv/warehouses", new { code = "SHOP", name = "Shop" });
        await Created("pos/tills", new { code = "T1", name = "Front", warehouseCode = "SHOP", cashAccountCode = "1010" });

        await Send(HttpMethod.Post, "pos/cash-reasons", Reason("X", "Out", "1010"), HttpStatusCode.UnprocessableEntity, "pos.cash_reason_account_invalid"); // the drawer itself
        await Send(HttpMethod.Post, "pos/cash-reasons", Reason("X", "Out", "9999"), HttpStatusCode.UnprocessableEntity, "pos.cash_reason_account_invalid");
        await Send(HttpMethod.Post, "pos/cash-reasons", Reason("X", "Out", "1015", 0m), HttpStatusCode.BadRequest, "pos.amount_invalid");
        await Created("pos/cash-reasons", Reason("safe", "Out", "1015"));
        await Created("pos/cash-reasons", Reason("CHANGE", "In", "1015"));
        await Created("pos/cash-reasons", Reason("TEA", "Out", "5300", 500m));
        await Send(HttpMethod.Post, "pos/cash-reasons", Reason("SAFE", "Out", "1015"), HttpStatusCode.Conflict, "pos.cash_reason_exists");

        var id = (await Created("pos/shifts", new { tillCode = "T1", cashier = "maker", openingFloat = 1000m })).GetProperty("id").GetGuid();
        var shift = $"pos/shifts/{id}";
        var moves = shift + "/cash-movements";
        await Send(HttpMethod.Post, moves, Cash("a", "TEA", 500.01m), HttpStatusCode.UnprocessableEntity, "pos.cash_over_limit");
        await Send(HttpMethod.Post, moves, Cash("a", "TEA", 0m), HttpStatusCode.BadRequest, "pos.amount_invalid");
        await Send(HttpMethod.Post, moves, Cash("a", "GHOST", 5m), HttpStatusCode.NotFound, "pos.cash_reason_not_found");
        var tea = await Send(HttpMethod.Post, moves, Cash("a", "tea", 120m));
        Assert.Equal(("Reason TEA", "Out", "Slip 7", "maker"),
            (tea.GetProperty("reason").GetString(), tea.GetProperty("direction").GetString(), tea.GetProperty("note").GetString(), tea.GetProperty("by").GetString()));
        await Send(HttpMethod.Post, moves, Cash("a", "TEA", 120m)); // the answer got lost: not taken out twice
        await Send(HttpMethod.Post, moves, Cash("b", "SAFE", 700m));
        await Send(HttpMethod.Post, moves, Cash("c", "CHANGE", 300m));
        var wrong = (await Send(HttpMethod.Post, moves, Cash("d", "SAFE", 900m))).GetProperty("id").GetGuid();
        await Send(HttpMethod.Post, $"{moves}/{wrong}/void", new { reason = " " }, HttpStatusCode.BadRequest, "pos.text_invalid");
        Assert.Equal("Typed wrong", (await Send(HttpMethod.Post, $"{moves}/{wrong}/void", new { reason = "Typed wrong" })).GetProperty("voidReason").GetString());
        await Send(HttpMethod.Post, $"{moves}/{wrong}/void", new { reason = "Again" }, HttpStatusCode.UnprocessableEntity, "pos.cash_movement_voided");
        await Send(HttpMethod.Post, "pos/cash-reasons/SAFE/active", new { isActive = false });
        await Send(HttpMethod.Post, moves, Cash("e", "SAFE", 5m), HttpStatusCode.NotFound, "pos.cash_reason_not_found");
        Assert.Equal(4, (await Send(HttpMethod.Get, moves, null)).GetArrayLength());

        // 1000 + 300 - 820 = 480; counted 480, so nothing is over or short.
        var closed = await Send(HttpMethod.Post, shift + "/close", new { countedCash = 480m });
        Assert.Equal((300m, 820m, 480m, 0m, true),
            (closed.GetProperty("cashIn").GetDecimal(), closed.GetProperty("cashOut").GetDecimal(), closed.GetProperty("expectedCash").GetDecimal(), closed.GetProperty("variance").GetDecimal(), closed.GetProperty("posted").GetBoolean()));
        await Send(HttpMethod.Post, moves, Cash("f", "TEA", 5m), HttpStatusCode.UnprocessableEntity, "pos.shift_closed");
        await Send(HttpMethod.Post, $"{moves}/{tea.GetProperty("id").GetGuid()}/void", new { reason = "Late" }, HttpStatusCode.UnprocessableEntity, "pos.shift_closed");

        using var scope = fixture.Factory.Services.CreateScope();
        await using var db = NpgsqlDataSource.Create(scope.ServiceProvider.GetRequiredService<PosDbContext>().Database.GetConnectionString()!);
        await using (var booked = db.CreateCommand("SELECT string_agg(a.code || ' ' || trim_scale(l.debit - l.credit), ', ' ORDER BY a.code) FROM ledger.journal_lines l JOIN ledger.accounts a ON a.id = l.account_id"))
        {
            Assert.Equal("1010 -520, 1015 400, 5300 120", await booked.ExecuteScalarAsync(Ct));
        }

        foreach (var sql in new[] { "DELETE FROM pos.cash_movements", "UPDATE pos.cash_movements SET amount = 1", "UPDATE pos.cash_movements SET void_reason = NULL WHERE void_reason IS NOT NULL", "DELETE FROM pos.cash_reasons", "UPDATE pos.shifts SET cash_out = 0" })
        {
            await using var command = db.CreateCommand(sql);
            await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Ct));
        }
    }
}
