using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Galleries.FollowBusiness.FollowBusiness;

namespace Frappe.Media.Presentation.Galleries.FollowBusiness;

internal static class BusinessEvents
{
    /// <summary>
    /// Follows what an event says of a business. One with no version could be older than the last: nobody would know that it
    /// was left out, so it is not taken.
    /// </summary>
    public static ValueTask<Result> FollowAsync<TEvent>(
        this ICommandHandler<Command, Result> handler,
        BusinessChange change,
        IncomingMessage<TEvent> incoming,
        CancellationToken cancellationToken
    )
        where TEvent : class =>
        incoming.AggregateVersion is { } version
            ? handler.Handle(new(change, new(version)), cancellationToken)
            : ValueTask.FromResult<Result>(GalleryErrors.NoVersion);
}
