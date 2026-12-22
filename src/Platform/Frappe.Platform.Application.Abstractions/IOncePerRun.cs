namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Does something once, however many attempts one run of a request, a message or a tick takes. When the connection to
/// the database is lost the platform runs all of it again; what was already counted somewhere else, or committed
/// before,
/// would be counted twice, and whoever asked would pay for it.
/// </summary>
/// <remarks>
/// It remembers in the memory of the process. A message that is delivered again, or a process that restarts, is another
/// run: a call to a provider still carries its idempotency key.
/// </remarks>
public interface IOncePerRun
{
    /// <summary>
    /// Runs the work, or gives what it gave in an attempt before. Work that throws is not remembered.
    /// </summary>
    /// <typeparam name="T">What the work gives.</typeparam>
    /// <param name="name">What it is, among the things this run does once.</param>
    /// <param name="work">What must not be done twice.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    ValueTask<T> RunAsync<T>(
        string name,
        Func<CancellationToken, ValueTask<T>> work,
        CancellationToken cancellationToken
    );
}
