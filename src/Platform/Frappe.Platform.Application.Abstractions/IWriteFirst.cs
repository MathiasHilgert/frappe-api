using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Writes a part of what a command does before the rest of it, for what the rest finds in its way: a unique name is
/// free only once the row that had it gives it up. It is committed with the rest, or not at all.
/// </summary>
/// <remarks>
/// The version that a caller sends in <c>If-Match</c> is not of this part. What it read is forgotten once it is
/// written, so the rest is judged by what the rest reads.
/// </remarks>
public interface IWriteFirst
{
    /// <summary>Runs the work and writes what it changed. Nothing may have been changed before it.</summary>
    /// <typeparam name="T">The full result type of the work.</typeparam>
    /// <param name="work">What is written first.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    ValueTask<T> RunAsync<T>(Func<CancellationToken, ValueTask<T>> work, CancellationToken cancellationToken)
        where T : IOutcome<T>;
}
