using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Translations.Application.Balance.CheckBalance.CheckBalance;

namespace Frappe.Translations.Presentation.Balance.CheckBalance;

[Schedule("0 20 * * * ?"), Global]
internal sealed class CheckBalanceJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
