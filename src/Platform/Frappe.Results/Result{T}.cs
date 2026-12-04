using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Frappe.Results;

/// <summary>
/// The outcome of an operation that can fail for business reasons: either a value or a <see cref="Failure"/> with at least one
/// <see cref="Error"/>. Business failures are values, not exceptions.
/// </summary>
/// <remarks>
/// A C# 15 union of two cases, the value (<typeparamref name="T"/>) and a <see cref="Failure"/>: a value, a failure and an error
/// convert to it implicitly, and a pattern reads the case back, so <c>if (placed is Failure failure) return failure;</c> propagates a
/// failure. It is a class-based union (<see cref="UnionAttribute"/> with a member provider) so a value is never boxed.
/// </remarks>
[Union]
public sealed class Result<T> : Result<T>.IUnionMembers
{
    private readonly T _value;
    private readonly Failure? _failure;

    private Result(T value)
    {
        _value = value;
    }

    private Result(Failure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        _value = default!;
        _failure = failure;
    }

    /// <summary>The union members the compiler uses: how each case enters the union, and how patterns read it back.</summary>
    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Required by C# 15 unions.")]
    public interface IUnionMembers
    {
        static Result<T> Create(T value) => new(value);

        static Result<T> Create(Failure value) => new(value);

        object? Value { get; }

        bool HasValue { get; }

        bool TryGetValue([MaybeNullWhen(false)] out T value);

        bool TryGetValue([MaybeNullWhen(false)] out Failure value);
    }

    /// <summary>The value of a successful result; read it after the failure check.</summary>
    /// <exception cref="InvalidOperationException">The result failed; the message names the first error code.</exception>
    public T Value => _failure is null
        ? _value
        : throw new InvalidOperationException($"The result failed with '{_failure.Errors[0].Code}' and has no value.");

    object? IUnionMembers.Value => _failure ?? (object?)_value;

    bool IUnionMembers.HasValue => _failure is not null || _value is not null;

#pragma warning disable CA2225 // Failure is the named alternative.
    public static implicit operator Result<T>(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(new Failure([error]));
    }
#pragma warning restore CA2225

    bool IUnionMembers.TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = _value;
        return _failure is null && _value is not null;
    }

    bool IUnionMembers.TryGetValue([MaybeNullWhen(false)] out Failure value)
    {
        value = _failure;
        return _failure is not null;
    }
}
