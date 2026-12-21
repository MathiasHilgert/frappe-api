namespace Frappe.Identity.Application.Ports;

/// <summary>
/// What is kept only while it is of use. Each delete takes a batch, and what is left waits for the next time.
/// </summary>
internal interface IOldRequests
{
    /// <summary>
    /// Registrations, password resets and changes of address nobody confirmed, whose last code was sent before that
    /// moment.
    /// </summary>
    Task DeleteRequestsAsync(DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>Changes of address confirmed before that moment, with the address the account had.</summary>
    Task DeleteEmailChangesAsync(DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>
    /// Sessions that ended before that moment: nobody used them for too long, they reached their age, or every session
    /// of their subject ended.
    /// </summary>
    Task DeleteSessionsAsync(DateTimeOffset before, CancellationToken cancellationToken);
}
