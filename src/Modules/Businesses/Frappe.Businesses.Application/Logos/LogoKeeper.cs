using Frappe.Businesses.Domain.Profiles;
using Frappe.Media.Contracts.Commands;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Logos;

/// <summary>Tells Media which picture is the logo, and which one is it no more: it deletes those that nobody uses.</summary>
internal sealed class LogoKeeper(IMessageSender sender)
{
    /// <summary>What a logo is used as, in the words that Media gives back. A business has one.</summary>
    public const string Use = "businesses.logo";

    /// <summary>Says what changed of the logo; nothing, when it is the same.</summary>
    /// <param name="profile">The profile, once it changed.</param>
    /// <param name="before">Its logo before that.</param>
    public void Tell(Profile profile, ChosenLogo before)
    {
        var now = ChosenLogo.Of(profile);
        if (now.Next is { } next && now.Revision != before.Revision)
            sender.Send(new UsePictureV1(next.Value, Use, now.Revision.Value, WithInline: true));

        // With the revision of the last choice, so one that is left and taken again ends up as that one says.
        foreach (var left in new[] { before.Seen, before.Next }.OfType<PictureId>().Where(one => !now.Has(one)))
            sender.Send(new RetirePictureV1(left.Value, Use, now.Revision.Value));
    }
}
