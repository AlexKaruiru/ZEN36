using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Zen36.SharedKernel;

/// <param name="Type">text, number, whole, day or choice.</param>
public sealed record ImportField(string Name, string Type, bool Required, IReadOnlyList<string>? Choices = null);

/// <summary>A list that can be filled from outside: contracts/imports.json, the same file for .NET and Java.</summary>
public sealed record ImportTargetInfo(string Code, string Module, string Permission, IReadOnlyList<ImportField> Fields)
{
    public static IReadOnlyList<ImportTargetInfo> All { get; } = Read();

    private static List<ImportTargetInfo> Read()
    {
        using var file = typeof(ImportTargetInfo).Assembly.GetManifestResourceStream("contracts/imports.json")!;
        return JsonSerializer.Deserialize<List<ImportTargetInfo>>(file, JsonSerializerOptions.Web)!;
    }
}

/// <summary>Takes records for one list, whatever module it is in. A module registers one for each code of its own in contracts/imports.json.</summary>
public interface IImportTarget
{
    string Code { get; }

    /// <param name="rows">Objects with the fields of the list, already of the right type.</param>
    Task<Result<ImportResult>> RunAsync(bool checkOnly, JsonArray rows, CancellationToken cancellationToken);
}

/// <param name="run">The import of the list, the same as behind its own address.</param>
public sealed class ImportTarget<TRow>(string code, Func<ImportRequest<TRow>, CancellationToken, Task<Result<ImportResult>>> run) : IImportTarget
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public string Code => code;

    public Task<Result<ImportResult>> RunAsync(bool checkOnly, JsonArray rows, CancellationToken cancellationToken) =>
        run(new ImportRequest<TRow>(checkOnly, rows.Deserialize<List<TRow>>(Json)!), cancellationToken);
}
