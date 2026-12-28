namespace Frappe.Businesses.Domain.Businesses;

/// <summary>Where a business is in its life. Only an open one works.</summary>
internal enum BusinessState
{
    Open = 0,

    /// <summary>Closed by its primary owner, who may still open it again. Its owners look, and change nothing.</summary>
    Closing = 1,

    /// <summary>Stopped by whoever runs the platform. Its owners look, and change nothing.</summary>
    Suspended = 2,

    /// <summary>Closed for good and kept: nobody enters it.</summary>
    Archived = 3,

    /// <summary>Nothing is kept of it but its id.</summary>
    Erased = 4,
}
