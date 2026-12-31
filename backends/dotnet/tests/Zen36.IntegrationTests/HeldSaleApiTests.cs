using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Pos.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>A basket set aside at one till and taken back at another, once, on PostgreSQL.</summary>
[Trait("Category", "Integration")]
public sealed class HeldSaleApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private static object Basket(string reference, string? note, decimal quantity = 2m) => new
    {
        clientReference = reference, note,
        lines = new[]
        {
            new { itemCode = "soda", pack = (string?)null, quantity, unitPrice = 60m, taxCode = (string?)"V16", priceChanged = false },
            new { itemCode = "SODA", pack = (string?)"Crate", quantity = 1m, unitPrice = 1300m, taxCode = (string?)null, priceChanged = true },
        },
    };

    [Fact]
    public async Task A_basket_is_held_at_one_till_and_recalled_once_at_another()
    {
        await Created("ledger/accounts", new { code = "1010", name = "Cash", type = "Asset" });
        await Created("inv/warehouses", new { code = "SHOP", name = "Shop" });
        await Created("inv/warehouses", new { code = "ANNEX", name = "Annex" });
        var shifts = new List<string>();
        foreach (var (till, warehouse) in new[] { ("T1", "SHOP"), ("T2", "SHOP"), ("T3", "ANNEX") })
        {
            await Created("pos/tills", new { code = till, name = till, warehouseCode = warehouse, cashAccountCode = "1010" });
            shifts.Add($"pos/shifts/{(await Created("pos/shifts", new { tillCode = till, cashier = "maker", openingFloat = 0m })).GetProperty("id").GetGuid()}");
        }

        var (one, two, annex) = (shifts[0], shifts[1], shifts[2]);
        await Send(HttpMethod.Post, one + "/held", new { clientReference = "x", lines = Array.Empty<object>() }, HttpStatusCode.BadRequest, "pos.held_sale_empty");
        await Send(HttpMethod.Post, one + "/held", Basket("x", null, 0m), HttpStatusCode.BadRequest, "pos.amount_invalid");
        await Send(HttpMethod.Post, $"pos/shifts/{Guid.NewGuid()}/held", Basket("x", null), HttpStatusCode.NotFound, "pos.shift_not_found");

        var held = await Send(HttpMethod.Post, one + "/held", Basket("a", " Red jacket "));
        var id = held.GetProperty("id").GetGuid();
        Assert.Equal(("T1", "Red jacket", "Held", "maker"),
            (held.GetProperty("tillCode").GetString(), held.GetProperty("note").GetString(), held.GetProperty("status").GetString(), held.GetProperty("heldBy").GetString()));
        Assert.Equal(id, (await Send(HttpMethod.Post, one + "/held", Basket("a", "Again"))).GetProperty("id").GetGuid()); // the answer got lost: not held twice
        var other = (await Send(HttpMethod.Post, one + "/held", Basket("b", null))).GetProperty("id").GetGuid();

        Assert.Equal([id, other], (await Send(HttpMethod.Get, two + "/held", null)).EnumerateArray().Select(h => h.GetProperty("id").GetGuid()));
        Assert.Equal(0, (await Send(HttpMethod.Get, annex + "/held", null)).GetArrayLength()); // sells other stock
        await Send(HttpMethod.Post, $"{annex}/held/{id}/recall", null, HttpStatusCode.NotFound, "pos.held_sale_not_found");

        var recalled = await Send(HttpMethod.Post, $"{two}/held/{id}/recall", null);
        var crate = recalled.GetProperty("lines")[1];
        Assert.Equal(("Recalled", "SODA", "Crate", 1300m, true),
            (recalled.GetProperty("status").GetString(), crate.GetProperty("itemCode").GetString(), crate.GetProperty("pack").GetString(), crate.GetProperty("unitPrice").GetDecimal(), crate.GetProperty("priceChanged").GetBoolean()));
        await Send(HttpMethod.Post, $"{two}/held/{id}/recall", null); // the same till may ask again
        await Send(HttpMethod.Post, $"{one}/held/{id}/recall", null, HttpStatusCode.Conflict, "pos.held_sale_gone");
        await Send(HttpMethod.Post, $"{one}/held/{id}/discard", null, HttpStatusCode.Conflict, "pos.held_sale_gone");

        // Both tills reach for the last one at the same moment.
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "maker");
        var race = await Task.WhenAll(client.PostAsync($"/api/v1/{one}/held/{other}/recall", null, Ct), client.PostAsync($"/api/v1/{two}/held/{other}/recall", null, Ct));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], race.Select(r => r.StatusCode).Order());
        Assert.Equal(0, (await Send(HttpMethod.Get, one + "/held", null)).GetArrayLength());

        // Discarded ones stay on record, and nothing of it counts as sold.
        var third = (await Send(HttpMethod.Post, one + "/held", Basket("c", null))).GetProperty("id").GetGuid();
        Assert.Equal("Discarded", (await Send(HttpMethod.Post, $"{one}/held/{third}/discard", null)).GetProperty("status").GetString());
        Assert.Equal(0, (await Send(HttpMethod.Get, one, null)).GetProperty("salesCount").GetInt32());

        using var scope = fixture.Factory.Services.CreateScope();

        // Selling ends on till 1: the next cashier opens it at once and takes over what was held, the drawer is counted later.
        var left = (await Send(HttpMethod.Post, one + "/held", Basket("d", null))).GetProperty("id").GetGuid();
        var ended = await Send(HttpMethod.Post, one + "/end-selling", null);
        Assert.Equal("Counting", ended.GetProperty("status").GetString());
        await Send(HttpMethod.Post, one + "/end-selling", null);
        await Send(HttpMethod.Post, one + "/held", Basket("e", null), HttpStatusCode.UnprocessableEntity, "pos.shift_closed");
        await Send(HttpMethod.Post, one + "/post", null, HttpStatusCode.UnprocessableEntity, "pos.shift_not_closed");
        var next = (await Created("pos/shifts", new { tillCode = "T1", cashier = "maker", openingFloat = 0m })).GetProperty("id").GetGuid();
        Assert.Equal(next, (await Send(HttpMethod.Get, "pos/shifts?tillCode=T1&openOnly=true", null)).EnumerateArray().Single().GetProperty("id").GetGuid());
        await Send(HttpMethod.Post, $"pos/shifts/{next}/held/{left}/recall", null);
        var closed = await Send(HttpMethod.Post, one + "/close", new { countedCash = 0m });
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        Assert.Equal(ended.GetProperty("endedAt").GetDateTimeOffset(), closed.GetProperty("endedAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        await Send(HttpMethod.Post, one + "/end-selling", null, HttpStatusCode.UnprocessableEntity, "pos.shift_closed");
        await Send(HttpMethod.Post, $"pos/shifts/{next}/end-selling", null);

        await using var db = NpgsqlDataSource.Create(scope.ServiceProvider.GetRequiredService<PosDbContext>().Database.GetConnectionString()!);
        await using (var who = db.CreateCommand($"SELECT ended_by FROM pos.held_sales WHERE id = '{third}'"))
        {
            Assert.Equal("maker", await who.ExecuteScalarAsync(Ct));
        }

        foreach (var sql in new[] { "DELETE FROM pos.held_sales", "UPDATE pos.held_sale_lines SET quantity = 1", $"UPDATE pos.held_sales SET note = 'x' WHERE id = '{third}'",
                     $"UPDATE pos.shifts SET status = 'Open' WHERE id = '{next}'", $"UPDATE pos.shifts SET ended_at = now() WHERE id = '{next}'" })
        {
            await using var command = db.CreateCommand(sql);
            await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Ct));
        }
    }
}
