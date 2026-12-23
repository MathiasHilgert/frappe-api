using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Primitives;

/// <summary>
/// An expected failure. The code is the contract and never changes; the message is English for developers.
/// </summary>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "Error is the name the authoring model uses; the rule only protects Visual Basic callers, which this repository never has."
)]
public sealed record Error
{
    /// <summary>The code of an error that carries one entry per invalid field.</summary>
    public const string InvalidRequestCode = "platform.request.invalid";

    private static readonly IReadOnlyList<FieldError> NoFieldErrors = [];

    private Error(
        string code,
        string message,
        ErrorKind kind,
        IReadOnlyList<FieldError> fieldErrors,
        TimeSpan? retryAfter = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Code = code;
        Message = message;
        Kind = kind;
        FieldErrors = fieldErrors;
        RetryAfter = retryAfter;
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorKind Kind { get; }

    /// <summary>The invalid fields of a request; empty for every other error.</summary>
    public IReadOnlyList<FieldError> FieldErrors { get; }

    /// <summary>
    /// How long to wait, for an error that says it is too soon; <see langword="null"/> for every other one.
    /// </summary>
    public TimeSpan? RetryAfter { get; }

    public static Error Validation(string code, string message) =>
        new(code, message, ErrorKind.Validation, NoFieldErrors);

    /// <summary>Builds the error of a request with one or more invalid fields.</summary>
    public static Error Validation(IReadOnlyList<FieldError> fieldErrors)
    {
        ArgumentNullException.ThrowIfNull(fieldErrors);
        if (fieldErrors.Count == 0)
            throw new ArgumentException("At least one field error is required.", nameof(fieldErrors));

        return new(InvalidRequestCode, "The request is invalid.", ErrorKind.Validation, [.. fieldErrors]);
    }

    public static Error NotFound(string code, string message) => new(code, message, ErrorKind.NotFound, NoFieldErrors);

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict, NoFieldErrors);

    public static Error BusinessRule(string code, string message) =>
        new(code, message, ErrorKind.BusinessRule, NoFieldErrors);

    public static Error Unavailable(string code, string message) =>
        new(code, message, ErrorKind.Unavailable, NoFieldErrors);

    /// <summary>What the caller asks for may be done, once <paramref name="retryAfter"/> has passed.</summary>
    public static Error TooSoon(string code, string message, TimeSpan retryAfter) =>
        new(code, message, ErrorKind.TooSoon, NoFieldErrors, retryAfter);

    /// <summary>
    /// The caller may do the operation, and asks for a part of it that needs another permission. It never says that
    /// something exists: what the caller may not know of is <see cref="NotFound"/>.
    /// </summary>
    public static Error Forbidden(string code, string message) =>
        new(code, message, ErrorKind.Forbidden, NoFieldErrors);
}
