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

    /// <summary>
    /// A Tuesday moves back to the Monday before; a Wednesday or a Thursday moves on to the Friday after. La Pampa
    /// moves the day of its public agents this way (law 643).
    /// </summary>
    ToMondayOrFriday,

    /// <summary>
    /// A Saturday moves back to the Friday before; a Sunday moves on to the Monday after. Tierra del Fuego moves the
    /// day of its state workers this way (law 1082).
    /// </summary>
    OffWeekend,
}
