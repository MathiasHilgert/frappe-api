using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>
/// How many times a business is closed. Each one is a mail to every owner, and so is opening it again, which is not counted:
/// it takes a closure.
/// </summary>
internal interface IClosureAllowance
{
    /// <summary>Takes one, or says how long until there is one.</summary>
    Task<TimeSpan?> TakeAsync(BusinessId business, CancellationToken cancellationToken);
}
