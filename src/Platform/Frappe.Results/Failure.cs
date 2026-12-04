namespace Frappe.Results;

/// <summary>The failed case of a <see cref="Result{T}"/> and a <see cref="Result"/>: at least one <see cref="Error"/>, in order.</summary>
public sealed class Failure
{
    public Failure(IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        Error[] copy = [.. errors];
        if (copy.Length == 0)
        {
            throw new ArgumentException("A failed result needs at least one error.", nameof(errors));
        }

        if (copy.Any(e => e is null))
        {
            throw new ArgumentException("A failed result cannot hold a null error.", nameof(errors));
        }

        Errors = copy;
    }

    public IReadOnlyList<Error> Errors { get; }
}
