using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Clients.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Clients.Application;

public sealed record ClientSummaryDto(Guid Id, string Code, string Name, ClientStage Stage, ClientStack? Stack, IReadOnlyList<string> Modules, DateOnly? GoLive, string ChangedBy, DateTimeOffset ChangedAt);

/// <summary>One field that a save changed, old and new as text.</summary>
public sealed record ClientChangeDto(string Field, string? From, string? To);

public sealed record ClientVersionDto(int Number, string? Note, string SavedBy, DateTimeOffset SavedAt, IReadOnlyList<ClientChangeDto> Changes);

/// <param name="Missing">Fields still needed before the client can be Ready; "needs:proc:inv" when a module lacks another.</param>
/// <param name="Versions">The newest first.</param>
public sealed record ClientDto(Guid Id, string Code, string Name, ClientStage Stage, int Version, ClientSetup Setup, IReadOnlyList<string> Missing, IReadOnlyList<ClientVersionDto> Versions);

/// <param name="ToDo">What is done by hand, in order.</param>
public sealed record ClientSettingsDto(string FileName, string Content, IReadOnlyList<string> ToDo);

public sealed record ClientOptionsDto(IReadOnlyList<SoldModule> Modules, IReadOnlyList<string> TimeZones);

public sealed record CreateClientRequest(string? Code, string? Name, ClientSetup? Setup);

/// <param name="Version">The version that was changed.</param>
public sealed record ChangeClientRequest(string? Name, ClientStage Stage, int Version, ClientSetup? Setup, string? Note);

public interface IClientStore
{
    Task<IReadOnlyList<Client>> ListAsync(CancellationToken cancellationToken);

    Task<Client?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The newest first.</summary>
    Task<IReadOnlyList<ClientVersion>> VersionsAsync(Guid clientId, CancellationToken cancellationToken);

    void Add(Client client);

    void Add(ClientVersion version);

    /// <summary>False: the code exists already, or someone else saved the client meanwhile.</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class ClientService(IClientStore store, ModuleCatalog catalog, ICurrentUser user, IClock clock)
{
    public const string View = "clients.setups.view";
    public const string Manage = "clients.setups.manage";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>What we sell: not the part that is always there, and not this module, which is ours.</summary>
    private readonly IReadOnlyList<SoldModule> _sold =
        [.. catalog.Modules.Where(m => !m.AlwaysOn && m.Code != "clients").Select(m => new SoldModule(m.Code, m.Name, [.. m.Needs.Where(n => n != "core")]))];

    public ClientOptionsDto Options() => new(_sold, BusinessTime.Zones);

    public async Task<IReadOnlyList<ClientSummaryDto>> ListAsync(CancellationToken ct) =>
    [
        .. (await store.ListAsync(ct)).Select(c =>
        {
            var s = Read(c.SetupJson);
            return new ClientSummaryDto(c.Id, c.Code, c.Name, c.Stage, s.Stack, s.Modules, s.GoLive, c.LastChangedBy, c.ModifiedAt ?? c.CreatedAt);
        }),
    ];

    public async Task<Result<ClientDto>> GetAsync(Guid id, CancellationToken ct) => await store.GetAsync(id, ct) is { } client ? await DtoAsync(client, ct) : ClientErrors.NotFound(id);

    public async Task<Result<ClientDto>> CreateAsync(CreateClientRequest r, CancellationToken ct)
    {
        var made = Client.Create(r.Code, r.Name);
        if (made.IsFailure)
        {
            return made.Error;
        }

        store.Add(made.Value);
        return await SaveAsync(made.Value, r.Name, ClientStage.Preparing, r.Setup, null, ClientErrors.Exists(made.Value.Code), ct);
    }

    public async Task<Result<ClientDto>> ChangeAsync(Guid id, ChangeClientRequest r, CancellationToken ct)
    {
        if (await store.GetAsync(id, ct) is not { } client)
        {
            return ClientErrors.NotFound(id);
        }

        return client.Version == r.Version ? await SaveAsync(client, r.Name, r.Stage, r.Setup, r.Note, ClientErrors.Changed, ct) : ClientErrors.Changed;
    }

    public async Task<Result<ClientSettingsDto>> SettingsAsync(Guid id, CancellationToken ct)
    {
        if (await store.GetAsync(id, ct) is not { } client)
        {
            return ClientErrors.NotFound(id);
        }

        var setup = Read(client.SetupJson);
        if (SetupRules.Missing(setup, _sold) is { Count: > 0 } missing)
        {
            return ClientErrors.Incomplete(missing);
        }

        var file = SettingsFile.For(setup);
        return new ClientSettingsDto(file.Name, file.Content, file.ToDo);
    }

    private async Task<Result<ClientDto>> SaveAsync(Client client, string? name, ClientStage stage, ClientSetup? wanted, string? note, Error clash, CancellationToken ct)
    {
        var setup = SetupRules.Check(wanted ?? new(), _sold);
        if (setup.IsFailure)
        {
            return setup.Error;
        }

        if (stage is ClientStage.Ready or ClientStage.Live && SetupRules.Missing(setup.Value, _sold) is { Count: > 0 } missing)
        {
            return ClientErrors.Incomplete(missing);
        }

        var version = client.Save(name, stage, JsonSerializer.Serialize(setup.Value, Json), note, user.UserName ?? "system", clock.UtcNow);
        if (version.IsFailure)
        {
            return version.Error;
        }

        store.Add(version.Value);
        return await store.TrySaveChangesAsync(ct) ? await DtoAsync(client, ct) : clash;
    }

    private async Task<ClientDto> DtoAsync(Client c, CancellationToken ct)
    {
        var setup = Read(c.SetupJson);
        var versions = await store.VersionsAsync(c.Id, ct);
        return new ClientDto(c.Id, c.Code, c.Name, c.Stage, c.Version, setup, SetupRules.Missing(setup, _sold),
            [.. versions.Select((v, i) => new ClientVersionDto(v.Number, v.Note, v.SavedBy, v.SavedAt, i + 1 < versions.Count ? Changes(versions[i + 1], v) : []))]);
    }

    private static List<ClientChangeDto> Changes(ClientVersion before, ClientVersion after)
    {
        var (old, now) = (Fields(before), Fields(after));
        return [.. now.Where(f => old.GetValueOrDefault(f.Key) != f.Value).Select(f => new ClientChangeDto(f.Key, old.GetValueOrDefault(f.Key), f.Value))];
    }

    private static Dictionary<string, string?> Fields(ClientVersion v)
    {
        // Read and written again, so that a version from before a field existed has it too.
        var fields = JsonSerializer.SerializeToNode(Read(v.SetupJson), Json)!.AsObject()
            .ToDictionary(f => f.Key, f => f.Value is JsonArray list ? string.Join(", ", list.Select(x => x!.ToString())) : f.Value?.ToString());
        fields["name"] = v.Name;
        fields["stage"] = v.Stage.ToString();
        return fields;
    }

    private static ClientSetup Read(string json) => JsonSerializer.Deserialize<ClientSetup>(json, Json)!;
}
