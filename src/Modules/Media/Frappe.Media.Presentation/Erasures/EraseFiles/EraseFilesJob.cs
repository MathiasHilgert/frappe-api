using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Media.Application.Erasures.EraseFiles.EraseFiles;

namespace Frappe.Media.Presentation.Erasures.EraseFiles;

[Schedule("0 5/10 * * * ?"), Global]
internal sealed class EraseFilesJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
