using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.DeleteOldCreationRequests;

internal sealed class DeleteOldCreationRequestsHandler(IOldCreationRequests old)
    : ICommandHandler<DeleteOldCreationRequests, Result>
{
    public async ValueTask<Result> Handle(DeleteOldCreationRequests command, CancellationToken cancellationToken)
    {
        await old.DeleteAsync(command.AsOf - CreationRequest.Kept, cancellationToken);
        return Result.Success;
    }
}
