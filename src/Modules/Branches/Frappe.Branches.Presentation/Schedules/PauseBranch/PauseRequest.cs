using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Schedules.PauseBranch.PauseBranch;

namespace Frappe.Branches.Presentation.Schedules.PauseBranch;

/// <summary>
/// Something to pause now. What was opened outside the hours stops too, and goes on after it if it had time left.
/// </summary>
/// <param name="Service">The whole branch, or one way it serves.</param>
/// <param name="Minutes">It ends after these minutes. One of this, <c>until</c> and <c>restOfDay</c>, and only
/// one.</param>
/// <param name="Until">It ends at this instant, with its offset (<c>2026-12-29T17:00:00-03:00</c>): with the day of
/// work at the latest.</param>
/// <param name="RestOfDay">It ends with the day of work.</param>
/// <param name="Reason">Why: a code of <c>/v1/branch-options</c>.</param>
internal sealed record PauseRequest(
    [property: JsonRequired] LiveScope Service,
    int? Minutes = null,
    [property: MapsTo<Instant>] string? Until = null,
    bool RestOfDay = false,
    [property: MapsTo<ClosingReasonCode>] string? Reason = null
)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var service = v.Field("service", Enum.IsDefined(Service) ? Result.Of(Service) : ServiceCode.Unknown);
        var until = v.Field("until", Instant.ReadEnd(Minutes, Until, RestOfDay));
        ClosingReasonCode? reason = Reason is null ? null : v.Field("reason", ClosingReasonCode.Create(Reason));
        return v.Build(() => new Command(id, service, until, reason));
    }
}
