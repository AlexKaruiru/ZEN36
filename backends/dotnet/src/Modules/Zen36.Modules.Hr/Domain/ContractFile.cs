using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

/// <summary>
/// A paper: the company's contract form with its letterhead, stamp or watermark (a template), or the signed copy of one contract.
/// The bytes lie in the store under its id. It is added or removed, never changed.
/// </summary>
public sealed class ContractFile : AuditableEntity
{
    public const int MaxName = 200;
    public const long MaxBytes = 25 * 1024 * 1024;

    private static readonly string[] Kinds = [".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".odt"];

    private ContractFile() { } // EF Core

    /// <summary>Null: a template.</summary>
    public Guid? ContractId { get; private set; }

    /// <summary>What a template is called.</summary>
    public string? Name { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public static Result<ContractFile> Template(string? name, string? fileName, string? contentType) =>
        name?.Trim() is { Length: > 0 and <= MaxName } title ? Create(null, title, fileName, contentType) : HrErrors.Invalid($"A template needs a name of up to {MaxName} characters.");

    public static Result<ContractFile> SignedCopy(StaffContract contract, string? fileName, string? contentType) =>
        Create(contract.Id, null, fileName, contentType);

    private static Result<ContractFile> Create(Guid? contractId, string? name, string? fileName, string? contentType)
    {
        var file = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/')).Trim();
        if (file.Length > MaxName || file.Any(char.IsControl) || !Kinds.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
        {
            return HrErrors.Invalid($"Choose a PDF, a picture (PNG, JPG) or a Word document, with a file name of up to {MaxName} characters.");
        }

        return new ContractFile
        {
            ContractId = contractId, Name = name, FileName = file,
            ContentType = contentType is { Length: > 0 and <= 100 } ? contentType : "application/octet-stream",
        };
    }

    /// <summary>How large it turned out to be; null: larger than allowed.</summary>
    public Result Kept(long? sizeBytes)
    {
        if (sizeBytes is null or 0)
        {
            return HrErrors.Invalid(sizeBytes is null ? $"The file is larger than {MaxBytes / 1024 / 1024} MB." : "The file is empty.");
        }

        SizeBytes = sizeBytes.Value;
        return Result.Success();
    }
}
