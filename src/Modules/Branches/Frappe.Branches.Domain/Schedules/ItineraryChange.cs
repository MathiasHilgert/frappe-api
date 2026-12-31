namespace Frappe.Branches.Domain.Schedules;

/// <summary>What changed of where a food truck goes.</summary>
internal enum ItineraryChange
{
    None,

    /// <summary>Who sees a place, and nothing of when it is there.</summary>
    Places,

    /// <summary>Where it is, or when.</summary>
    Route,
}
