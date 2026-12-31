namespace Frappe.Branches.Domain.Branches;

/// <summary>What a branch lacks to be put in service.</summary>
internal enum Missing
{
    /// <summary>Somewhere to be.</summary>
    Address = 0,

    /// <summary>Hours on one day at least.</summary>
    Hours = 1,

    /// <summary>A stop ahead, for a food truck.</summary>
    Stops = 2,

    /// <summary>A telephone, WhatsApp or mail, its own or of its business.</summary>
    Contact = 3,

    /// <summary>A way of serving.</summary>
    Offers = 4,
}
