using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

/// <summary>
/// Work that whoever runs the platform starts by hand, on the server: <c>/app/host give-account-back --email ...</c> in
/// the Jobs host. It has no route, so nobody reaches it from outside. It runs in the pipeline, as the platform itself
/// and in no tenant, but for one that says it works in one.
/// </summary>
public interface IOperatorCommand
{
    /// <summary>
    /// The options it takes, besides <c>--by</c>, <c>--reason</c> and <c>--tenant</c>. The platform refuses any other before
    /// it runs.
    /// </summary>
    IReadOnlyCollection<string> Options { get; }

    /// <param name="options">What follows the name of the command: <c>--email ana@example.com</c> is
    /// <c>email</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <summary>Does the work. A failure is told by its code, and the process ends with 1.</summary>
    ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken);
}
