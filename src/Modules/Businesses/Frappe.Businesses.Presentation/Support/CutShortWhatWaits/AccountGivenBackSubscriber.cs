using Frappe.Identity.Contracts.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Support.CutShortWhatWaits.CutShortWhatWaits;

namespace Frappe.Businesses.Presentation.Support.CutShortWhatWaits;

/// <summary>Support gave an account back: whoever had it may have invited somebody, or offered a business.</summary>
internal sealed class AccountGivenBackSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<AccountGivenBackV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<AccountGivenBackV1> incoming,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(incoming);
        return await handler.Handle(
            new(new(incoming.Payload.AccountId), incoming.Payload.GivenBackAt),
            cancellationToken
        );
    }
}
