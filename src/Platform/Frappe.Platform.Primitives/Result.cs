using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Primitives;

/// <summary>The outcome of an operation that returns no value: success, or an expected failure.</summary>
public sealed class Result : IOutcome<Result>
{
    private readonly Error? _error;

    private Result(Error? error) => _error = error;

    public static Result Success { get; } = new(null);

    public bool IsSuccess => _error is null;

    public bool IsFailure => _error is not null;

    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    [SuppressMessage(
        "Usage",
        "CA2225:Operator overloads have named alternates",
        Justification = "The named alternates are Result.Of and Result.Failure."
    )]
    public static implicit operator Result(Error error) => Failure(error);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(error);
    }

    public static Result<T> Of<T>(T value) => Result<T>.CreateSuccess(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.CreateFailure(error);
}
