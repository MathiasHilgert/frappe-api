using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>A part of the day with a name, such as breakfast. It informs, and opens nothing.</summary>
internal sealed class DayMoment : Option<MomentCode>
{
    private DayMoment(MomentCode id, LocalizedText name, int position)
        : base(id, name, position) { }

    public static DayMoment List(MomentCode code, LocalizedText name, int position) => new(code, name, position);

    public void Become(LocalizedText name, int position) => Offer(name, position);
}
