namespace Frappe.Geo.Domain.Holidays;

/// <summary>Where the dates of a calendar come from, from the least to the most trusted.</summary>
internal enum CalendarStatus
{
    /// <summary>Worked out from the rules of the law; a decree may still move them.</summary>
    Provisional,

    /// <summary>Taken from the file the government publishes.</summary>
    Official,

    /// <summary>Corrected by a reviewed file of the repository.</summary>
    Reviewed,
}
