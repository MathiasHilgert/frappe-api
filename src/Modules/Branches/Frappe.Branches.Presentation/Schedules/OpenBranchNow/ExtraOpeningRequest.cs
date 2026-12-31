using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Schedules.OpenBranchNow.OpenBranchNow;

namespace Frappe.Branches.Presentation.Schedules.OpenBranchNow;

/// <summary>Something to open now, outside its hours.</summary>
/// <param name="Service">The whole branch, or one way it serves.</param>
/// <param name="Minutes">It ends after these minutes. One of this, <c>until</c> and <c>restOfDay</c>, and only one.</param>
/// <param name="Until">It ends at this instant, with its offset: with the day of work at the latest.</param>
/// <param name="RestOfDay">It ends with the day of work.</param>
internal sealed record ExtraOpeningRequest(
    [property: JsonRequired] LiveScope Service,
    int? Minutes = null,
    DateTimeOffset? Until = null,
    bool RestOfDay = false
)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var until = v.Field("until", LiveEnd.Create(Minutes, Until, RestOfDay));
        return v.Build(() => new Command(id, Service, until));
    }
}
