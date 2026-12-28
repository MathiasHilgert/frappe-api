using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Media.Contracts.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Logos.ShowLogo.ShowLogo;

namespace Frappe.Businesses.Presentation.Logos.ShowLogo;

/// <summary>The pictures of every module arrive here, and only the logo is of this one.</summary>
[AlreadyHandled(BusinessErrors.NotFoundCode)]
internal sealed class ShowLogoSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<PictureReadyV1>
{
    public async ValueTask<Result> Handle(IncomingMessage<PictureReadyV1> incoming, CancellationToken cancellationToken)
    {
        var picture = incoming.Payload;
        if (!string.Equals(picture.UsedAs, LogoKeeper.Use, StringComparison.Ordinal))
            return Result.Success;

        var png = picture.InlinePng is { } inline ? Convert.FromBase64String(inline) : null;
        ReadyLogo logo = new(new(picture.PictureId), picture.LargeUrl, picture.SmallUrl, png);
        return await handler.Handle(new(logo, new(picture.Revision)), cancellationToken);
    }
}
