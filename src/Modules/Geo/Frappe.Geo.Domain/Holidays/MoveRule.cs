namespace Frappe.Geo.Domain.Holidays;

/// <summary>How a holiday that falls on some weekdays moves to another day.</summary>
internal enum MoveRule
{
    /// <summary>It stays where it falls.</summary>
    None,

    /// <summary>
    /// A Tuesday or a Wednesday moves back to the Monday before; a Thursday or a Friday moves on to the next Monday.
    /// Argentina moves its movable holidays this way (law 27,399).
    /// </summary>
    ToMonday,
}
