using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>A shift and where it was loaded, so that whoever is refused knows which one to change.</summary>
/// <param name="Shift">The shift.</param>
/// <param name="Where">The day of the week, or the date.</param>
/// <param name="Service">The way of serving it is of; none for the one of the branch.</param>
internal sealed record LoadedShift(Shift Shift, string Where, Service? Service)
{
    public override string ToString() =>
        Service is null ? $"{Where} {Shift}" : $"{Where} {Shift} ({ServiceCode.Of(Service.Value)})";
}
