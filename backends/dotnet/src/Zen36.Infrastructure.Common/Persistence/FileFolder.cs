using Zen36.SharedKernel;

namespace Zen36.Infrastructure.Common.Persistence;

/// <summary>Files in one folder as &lt;last two characters&gt;/&lt;id&gt;, without their own name: nothing there can be run or guessed.</summary>
public class FileFolder(Func<string> path) : IFileStore
{
    public bool IsReady => !string.IsNullOrWhiteSpace(path());

    public async Task<long?> SaveAsync(Guid id, Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        var file = PathOf(id);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        try
        {
            await using var target = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            long size = 0;
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if ((size += read) > maxBytes)
                {
                    return null;
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            return size;
        }
        catch
        {
            Delete(id);
            throw;
        }
    }

    public Stream? Open(Guid id) => IsReady && File.Exists(PathOf(id)) ? new FileStream(PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, useAsync: true) : null;

    public void Delete(Guid id) => File.Delete(PathOf(id));

    // Ids are time ordered: the last characters spread them, the first would not.
    private string PathOf(Guid id) => Path.Combine(Path.GetFullPath(path()), id.ToString("N")[^2..], id.ToString("N"));
}
