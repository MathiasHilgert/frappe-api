using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.AddStop;

internal sealed class AddStopHandler(HeldSchedules schedules, StopPlaces places, TimeProvider time)
    : ICommandHandler<AddStop, Result<ShownStop>>
{
    public async ValueTask<Result<ShownStop>> Handle(AddStop command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var now = time.GetUtcNow();
        var (stop, confirms) = (command.Stop, command.ConfirmsDistance);
        var city = await places.LoadAsync(held.Value, stop, confirms, now, cancellationToken);
        if (city.IsFailure)
            return city.Error;

        var today = held.Value.Schedule.AsTimetable(hasStops: true).DayOf(now);
        Dictionary<string, string> names = new(StringComparer.Ordinal) { [city.Value.Code] = city.Value.Name };
        return ShownStop.Of(stop, today, names);
    }
}
