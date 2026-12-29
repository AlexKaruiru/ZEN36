namespace Zen36.SharedKernel;

/// <param name="CheckOnly">Do everything, report what is wrong, and undo it.</param>
public sealed record ImportRequest<TRow>(bool CheckOnly, IReadOnlyList<TRow> Rows);

/// <param name="Row">Place in the rows sent, from 1.</param>
public sealed record ImportProblem(int Row, string Code, string Message);

/// <param name="Saved">True only when every row was good and this was not just a check.</param>
public sealed record ImportResult(bool Saved, int Rows, IReadOnlyList<ImportProblem> Problems);

/// <summary>What an import needs from a module's unit of work.</summary>
public interface IRowImportUnit
{
    /// <summary>Commits when the work succeeds, rolls back when it fails. Joins a transaction that is already open.</summary>
    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    /// <summary>Lets go of the records already sent to the database; otherwise each save compares all of them again.</summary>
    void Forget() { }
}

/// <summary>
/// Takes many records in one go, each through the same step as the form for one record, so an import cannot bring in what the form refuses. One
/// transaction: all rows are saved or none. A row may use what a row above it brought in.
/// </summary>
public static class RowImport
{
    public const int MaxRows = 2000;

    private static readonly Error Undo = Error.Rule("import.undo", "Not saved.");

    /// <param name="create">The step for one record.</param>
    public static async Task<Result<ImportResult>> RunAsync<TRow, TRecord>(
        IRowImportUnit unit,
        ImportRequest<TRow> request,
        Func<TRow, CancellationToken, Task<Result<TRecord>>> create,
        CancellationToken cancellationToken)
    {
        if (request.Rows.Count is 0 or > MaxRows)
        {
            return Error.Validation("import.rows", $"Send 1 to {MaxRows} rows at a time.");
        }

        var problems = new List<ImportProblem>();
        var saved = await unit.InTransactionAsync<bool>(async ct =>
        {
            for (var i = 0; i < request.Rows.Count; i++)
            {
                var created = await create(request.Rows[i], ct);
                if (created.IsFailure)
                {
                    problems.Add(new ImportProblem(i + 1, created.Error.Code, Words(created.Error)));
                }

                unit.Forget();
            }

            return problems.Count > 0 || request.CheckOnly ? Undo : true;
        }, cancellationToken);
        return new ImportResult(saved.IsSuccess, request.Rows.Count, problems);
    }

    private static string Words(Error error) =>
        error.Details is { Count: > 0 } details ? string.Join(" ", details.SelectMany(d => d.Value).Distinct()) : error.Message;
}
