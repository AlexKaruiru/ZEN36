namespace Zen36.SharedKernel;

/// <summary>
/// Rung 1 of the base-class ladder: an Id only. Use for child rows and immutable records that need no
/// who/when stamps of their own (e.g. journal lines). See Auditing/README.md for which rung to pick.
/// Ids are UUID v7 (time ordered), so inserts stay index friendly.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
}
