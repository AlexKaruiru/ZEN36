using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Zen36.Modules.Edms.Application.Interfaces;
using Zen36.Modules.Edms.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Edms.Infrastructure.Storage;

/// <summary>
/// Files under Edms:StoragePath as &lt;root&gt;/ab/cd/&lt;sha256&gt;. Written to a temp file while hashing, then moved
/// into place; an existing file with the same hash is kept (same bytes), so nothing is ever overwritten.
/// </summary>
// Not yet: S3 / Azure Blob stores, encryption at rest, virus scanning, clean-up of unreferenced files.
public sealed class FileSystemContentStore(IOptionsMonitor<EdmsOptions> options) : IContentStore
{
    private string Root => Path.GetFullPath(options.CurrentValue.StoragePath);

    public async Task<Result<(string Sha256, long SizeBytes)>> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        var tempDir = Path.Combine(Root, "tmp");
        Directory.CreateDirectory(tempDir);
        var temp = Path.Combine(tempDir, Guid.NewGuid().ToString("N"));
        try
        {
            string sha;
            long size = 0;
            await using (var target = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    size += read;
                    if (size > maxBytes)
                    {
                        return EdmsErrors.FileTooLarge(maxBytes);
                    }

                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                sha = Convert.ToHexStringLower(hash.GetHashAndReset());
            }

            if (size == 0)
            {
                return EdmsErrors.FileEmpty;
            }

            var final = PathFor(sha);
            Directory.CreateDirectory(Path.GetDirectoryName(final)!);
            if (!File.Exists(final))
            {
                try
                {
                    File.Move(temp, final);
                }
                catch (IOException) when (File.Exists(final))
                {
                    // Same bytes stored by a parallel upload.
                }
            }

            return (sha, size);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public Task<Stream?> OpenAsync(string sha256, CancellationToken cancellationToken)
    {
        if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
        {
            return Task.FromResult<Stream?>(null);
        }

        var path = PathFor(sha256);
        return Task.FromResult<Stream?>(File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null);
    }

    private string PathFor(string sha) => Path.Combine(Root, sha[..2], sha[2..4], sha);
}
