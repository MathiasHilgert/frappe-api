using Frappe.Platform.Application.Abstractions;

namespace Frappe.Platform.Messaging;

/// <summary>
/// Sends a module-private message for later: the row joins the outbox in the current unit of work, and the stream
/// holds the message until it is due.
/// </summary>
public interface IMessageScheduler
{
    /// <summary>Schedules a message of the current module.</summary>
    /// <param name="message">The module-private message.</param>
    /// <param name="deliverAt">When it is delivered. A moment already past means at once.</param>
    /// <param name="subjectId">What the message is about, carried in its envelope as the aggregate id.</param>
    void Schedule(IInternalMessage message, DateTimeOffset deliverAt, string? subjectId = null);
}
