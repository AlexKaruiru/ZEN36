using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Contract templates and signed copies. Kept here and not in Documents: only who may see staff records may see them.</summary>
// Not yet: filling a template in with the person's details (HR-62), a virus scan.
public sealed class ContractFileService(IHrRecords records, IHrUnitOfWork unitOfWork, IContractFileStore files, LeaveService leave)
{
    public async Task<IReadOnlyList<ContractFileDto>> TemplatesAsync(CancellationToken ct) =>
        [.. (await records.ListAsync<ContractFile>(f => f.ContractId == null, ct)).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.CreatedAt).Select(Dto)];

    public Task<Result<ContractFileDto>> AddTemplateAsync(string? name, string? fileName, string? contentType, Stream content, CancellationToken ct) =>
        KeepAsync(ContractFile.Template(name, fileName, contentType), content, ct);

    /// <summary>Also for contracts that are history: papers are often scanned later.</summary>
    public async Task<Result<ContractFileDto>> AddToContractAsync(Guid contractId, string? fileName, string? contentType, Stream content, CancellationToken ct)
    {
        if ((await records.ListAsync<StaffContract>(c => c.Id == contractId, ct)).SingleOrDefault() is not { } contract)
        {
            return HrErrors.NotFound("The contract");
        }

        return await IsOwnAsync(contract, ct) ? HrErrors.OwnRecord : await KeepAsync(ContractFile.SignedCopy(contract, fileName, contentType), content, ct);
    }

    public async Task<Result<(Stream Content, ContractFile File)>> OpenAsync(Guid id, CancellationToken ct) =>
        await FindAsync(id, ct) is { } file && files.Open(id) is { } content ? (content, file) : HrErrors.NotFound("The file");

    public async Task<Result> RemoveAsync(Guid id, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } file)
        {
            return HrErrors.NotFound("The file");
        }

        if (file.ContractId is { } contractId && await IsOwnAsync((await records.ListAsync<StaffContract>(c => c.Id == contractId, ct)).Single(), ct))
        {
            return HrErrors.OwnRecord;
        }

        records.Remove(file);
        await unitOfWork.SaveChangesAsync(ct);
        files.Delete(id);
        return Result.Success();
    }

    internal static ContractFileDto Dto(ContractFile f) => new(f.Id, f.Name, f.FileName, f.SizeBytes, f.CreatedBy, f.CreatedAt);

    private async Task<ContractFile?> FindAsync(Guid id, CancellationToken ct) => (await records.ListAsync<ContractFile>(f => f.Id == id, ct)).SingleOrDefault();

    private async Task<bool> IsOwnAsync(StaffContract contract, CancellationToken ct) => (await leave.MeAsync(ct))?.Id == contract.EmployeeId;

    private async Task<Result<ContractFileDto>> KeepAsync(Result<ContractFile> made, Stream content, CancellationToken ct)
    {
        if (made.IsFailure)
        {
            return made.Error;
        }

        if (!files.IsReady)
        {
            return HrErrors.Invalid("Files cannot be kept yet: no folder is set (Hr:StoragePath).");
        }

        var file = made.Value;
        try
        {
            var kept = file.Kept(await files.SaveAsync(file.Id, content, ContractFile.MaxBytes, ct));
            if (kept.IsFailure)
            {
                files.Delete(file.Id);
                return kept.Error;
            }

            records.Add(file);
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch
        {
            files.Delete(file.Id);
            throw;
        }

        return Dto(file);
    }
}
