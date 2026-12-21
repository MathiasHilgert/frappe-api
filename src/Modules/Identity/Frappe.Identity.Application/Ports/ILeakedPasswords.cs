using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>The passwords that are in known leaks, kept by an outside service.</summary>
internal interface ILeakedPasswords
{
    /// <summary>
    /// Whether it is one of them. When the service does not answer nobody knows, and it is taken as one that is not:
    /// an outside service never stops people from registering.
    /// </summary>
    Task<bool> HasAsync(NewPassword password, CancellationToken cancellationToken);
}
