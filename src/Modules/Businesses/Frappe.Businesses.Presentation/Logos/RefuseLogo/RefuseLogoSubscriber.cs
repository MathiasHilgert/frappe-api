using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Media.Contracts.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Logos.RefuseLogo.RefuseLogo;

namespace Frappe.Businesses.Presentation.Logos.RefuseLogo;

/// <summary>The pictures of every module arrive here, and only the logo is of this one.</summary>
[AlreadyHandled(BusinessErrors.NotFoundCode)]
internal sealed class RefuseLogoSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<PictureRefusedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<PictureRefusedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var picture = incoming.Payload;
        if (!string.Equals(picture.UsedAs, LogoKeeper.Use, StringComparison.Ordinal))
            return Result.Success;

        return await handler.Handle(
            new(new(picture.PictureId), new(picture.Revision), ReasonOf(picture.Reason)),
            cancellationToken
        );
    }

    /// <summary>A reason that Media adds later is told as the one that invites to try again.</summary>
    private static LogoRefusal ReasonOf(string reason) =>
        reason switch
        {
            "missing" => LogoRefusal.Missing,
            "not_a_picture" => LogoRefusal.NotAPicture,
            "unreadable" => LogoRefusal.Unreadable,
            "too_big" => LogoRefusal.TooBig,
            _ => LogoRefusal.Failed,
        };
}
