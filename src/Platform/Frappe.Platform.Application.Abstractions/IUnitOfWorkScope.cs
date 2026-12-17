using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Opens a unit of work for one inner command of a handler marked <see cref="ExternalEffectAttribute"/>, which
/// runs with no ambient unit of work. It cannot be used while another unit of work is open.
/// </summary>
public interface IUnitOfWorkScope
{
    /// <summary>Runs the work in a new unit of work under the trigger's principal and commits it on success.</summary>
    /// <typeparam name="T">The full result type of the work.</typeparam>
    /// <param name="work">The inner command to run.</param>
    /// <param name="writesInbox">Whether this unit of work records the trigger's message as processed.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    ValueTask<T> RunAsync<T>(
        Func<CancellationToken, ValueTask<T>> work,
        bool writesInbox,
        CancellationToken cancellationToken
    )
        where T : IOutcome<T>;
}
