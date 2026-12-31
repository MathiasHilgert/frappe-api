using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Branches;

/// <summary>What a branch tells of itself, in the closest language there is to the one of whoever reads.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Language">The language it is in, which may be another than the one that was asked for.</param>
/// <param name="IsInherited">Whether it is what its business tells, because the branch tells nothing of its
/// own.</param>
internal sealed record ShownDescription(string Text, string Language, bool IsInherited)
{
    public static ShownDescription? Of(TranslatedText? own, BusinessText? inherited, ICurrentLocale current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (own is not null)
            return new(own.For(current.Reader), own.LanguageFor(current.Reader).Value, IsInherited: false);

        return inherited is null ? null : new(inherited.Text, inherited.Language, IsInherited: true);
    }

    /// <summary>Only its language: what somebody writes of a small place may hold a telephone.</summary>
    public override string ToString() => $"{nameof(ShownDescription)} {Language}";
}
