using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Logos;

/// <summary>What the logo of a profile was at some moment, to know afterwards what changed.</summary>
/// <param name="Seen">The one that is seen.</param>
/// <param name="Next">The one that was chosen and is not seen yet.</param>
/// <param name="Revision">Which choice it is.</param>
internal sealed record ChosenLogo(PictureId? Seen, PictureId? Next, LogoRevision Revision)
{
    public bool IsSeen => Seen is not null;

    public static ChosenLogo Of(Profile profile) => new(profile.Logo, profile.NextLogo, profile.LogoRevision);

    public bool Has(PictureId picture) => picture == Seen || picture == Next;
}
