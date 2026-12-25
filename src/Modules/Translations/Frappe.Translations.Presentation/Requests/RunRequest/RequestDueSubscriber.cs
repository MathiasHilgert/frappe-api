using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Requests;
using Command = Frappe.Translations.Application.Requests.RunRequest.RunRequest;

namespace Frappe.Translations.Presentation.Requests.RunRequest;

internal sealed class RequestDueSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<RequestDue>
{
    public ValueTask<Result> Handle(IncomingMessage<RequestDue> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new(incoming.Payload.RequestId), new(incoming.Payload.Revision)), cancellationToken);
}
