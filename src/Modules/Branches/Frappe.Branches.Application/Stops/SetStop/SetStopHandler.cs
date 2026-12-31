using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.SetStop;

internal sealed class SetStopHandler(HeldSchedules schedules, StopPlaces places, TimeProvider time)
    : ICommandHandler<SetStop, Result>
{
    public async ValueTask<Result> Handle(SetStop command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        if (held.Value.Schedule.Stops.All(stop => stop.Id != command.Stop.Id))
            return StopErrors.NotFound;

        var city = await places.LoadAsync(
            held.Value,
            command.Stop,
            command.ConfirmsDistance,
            time.GetUtcNow(),
            cancellationToken
        );
        return city.IsFailure ? city.Error : Result.Success;
    }
}
