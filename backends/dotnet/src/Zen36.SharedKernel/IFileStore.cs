namespace Zen36.SharedKernel;

/// <summary>The files of a module, by id. What each of them is stands in the module's own tables.</summary>
public interface IFileStore
{
    /// <summary>False while no folder is set.</summary>
    bool IsReady { get; }

    /// <summary>The size; null when it is larger than allowed (the caller deletes what was written).</summary>
    Task<long?> SaveAsync(Guid id, Stream content, long maxBytes, CancellationToken cancellationToken);

    /// <summary>Null when it is not there.</summary>
    Stream? Open(Guid id);

    void Delete(Guid id);
}
