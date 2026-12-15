namespace Zen36.SharedKernel;

/// <summary>How an error maps to HTTP: Validation 400, NotFound 404, Conflict 409, Rule 422, Failure 500.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Rule,
    Failure,
}

/// <summary>An expected failure. <see cref="Code"/> is stable (e.g. ledger.journal_unbalanced) and goes to ProblemDetails.</summary>
public sealed record Error(
    string Code,
    string Message,
    ErrorType Type,
    IReadOnlyDictionary<string, string[]>? Details = null)
{
    public static Error Validation(string code, string message, IReadOnlyDictionary<string, string[]>? details = null) =>
        new(code, message, ErrorType.Validation, details);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    /// <summary>A business rule was broken (e.g. unbalanced journal).</summary>
    public static Error Rule(string code, string message) => new(code, message, ErrorType.Rule);

    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure);
}
