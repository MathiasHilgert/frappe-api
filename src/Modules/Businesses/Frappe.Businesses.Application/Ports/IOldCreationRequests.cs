namespace Frappe.Businesses.Application.Ports;

internal interface IOldCreationRequests
{
    /// <summary>Deletes a batch of the requests kept before that moment. What is left waits for the next time.</summary>
    Task DeleteAsync(DateTimeOffset before, CancellationToken cancellationToken);
}
