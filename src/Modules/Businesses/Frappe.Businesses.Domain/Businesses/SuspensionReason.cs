namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// Why whoever runs the platform stopped a business. Its owners are told this and nothing else: what support wrote about the
/// case is in the audit alone.
/// </summary>
internal enum SuspensionReason
{
    /// <summary>Its name or its logo may be of another business.</summary>
    Identity = 0,

    /// <summary>A use that the terms do not allow.</summary>
    Misuse = 1,

    /// <summary>Something odd happens in it, and it is stopped to protect it.</summary>
    Security = 2,

    /// <summary>None of the others.</summary>
    Review = 3,
}
