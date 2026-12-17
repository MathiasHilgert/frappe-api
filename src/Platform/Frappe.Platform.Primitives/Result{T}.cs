using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Primitives;

/// <summary>The outcome of an operation that returns a value: the value, or an expected failure.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class Result<T> : IOutcome<Result<T>>
{
    private readonly T? _value;
    private readonly Error? _error;

    private Result(T? value, Error? error)
    {
        _value = value;
        _error = error;
    }

    public bool IsSuccess => _error is null;

    public bool IsFailure => _error is not null;

    public T Value =>
        _error is null ? _value! : throw new InvalidOperationException($"A failed result has no value: {_error.Code}.");

    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    [SuppressMessage(
        "Usage",
        "CA2225:Operator overloads have named alternates",
        Justification = "The named alternates are Result.Of and Result.Failure."
    )]
    public static implicit operator Result<T>(T value) => CreateSuccess(value);

    [SuppressMessage(
        "Usage",
        "CA2225:Operator overloads have named alternates",
        Justification = "The named alternates are Result.Of and Result.Failure."
    )]
    public static implicit operator Result<T>(Error error) => CreateFailure(error);

    static Result<T> IOutcome<Result<T>>.Failure(Error error) => CreateFailure(error);

    internal static Result<T> CreateSuccess(T value) => new(value, null);

    internal static Result<T> CreateFailure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(default, error);
    }
}
