using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Branches.Application.Holidays.AskHolidays.AskHolidays;

namespace Frappe.Branches.Presentation.Holidays.AskHolidays;

/// <summary>Once a day, in the morning of America: whoever has to answer is awake.</summary>
[Schedule("0 20 12 * * ?"), PerTenant]
internal sealed class AskHolidaysJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
