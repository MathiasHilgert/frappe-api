using Frappe.Branches.Application.Branches;

namespace Frappe.Branches.Application.Schedules;

/// <summary>The place of a stop, for one of the owners.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Street">Its street and number, when it has one.</param>
/// <param name="Locality">Its city.</param>
/// <param name="Point">Where it is on the map, when somebody said it.</param>
internal sealed record ShownStopPlace(string Name, string? Street, NamedLocality Locality, ShownPoint? Point)
{
    // It may be somebody's home.
    public override string ToString() => nameof(ShownStopPlace);
}
