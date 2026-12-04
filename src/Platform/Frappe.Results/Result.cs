using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Frappe.Results;

/// <summary>
/// The outcome of an operation that produces no value: a success, or a <see cref="Failure"/> with at least one <see cref="Error"/>.
/// </summary>
/// <remarks>
/// A C# 15 union with one case, <see cref="Failure"/>; a success is the state without a value. A failure and an error convert to it
/// implicitly, and <c>if (cancelled is Failure failure) return failure;</c> is the one failure check, as on <see cref="Result{T}"/>.
/// </remarks>
[Union]
public sealed class Result : Result.IUnionMembers
{
    private static readonly Result Succeeded = new(null);

    private readonly Failure? _failure;

    private Result(Failure? failure) => _failure = failure;

    /// <summary>The union members the compiler uses: how a failure enters the union, and how patterns read it back.</summary>
    public interface IUnionMembers
    {
        static Result Create(Failure value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return new(value);
        }

        object? Value { get; }

        bool HasValue { get; }

        bool TryGetValue([MaybeNullWhen(false)] out Failure value);
    }

    object? IUnionMembers.Value => _failure;

    bool IUnionMembers.HasValue => _failure is not null;

#pragma warning disable CA2225 // Failure is the named alternative.
    public static implicit operator Result(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(new Failure([error]));
    }
#pragma warning restore CA2225

    public static Result Success() => Succeeded;

    bool IUnionMembers.TryGetValue([MaybeNullWhen(false)] out Failure value)
    {
        value = _failure;
        return _failure is not null;
    }
}
