using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Media.Application.Pictures.DeletePictures.DeletePictures;

namespace Frappe.Media.Presentation.Pictures.DeletePictures;

/// <summary>Also of a business that is closed or suspended, however long: what is over there is over too.</summary>
[Schedule("0 25 4 * * ?"), PerTenant(IncludesClosed = true)]
internal sealed class DeletePicturesJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
