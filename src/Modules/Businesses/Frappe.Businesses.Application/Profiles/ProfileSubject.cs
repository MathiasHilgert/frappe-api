using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Profiles;

/// <summary>
/// What tells one text of one profile from every other text of the platform. Each has its own, so a change of one does not
/// take the place of what the other waits for.
/// </summary>
internal static class ProfileSubject
{
    private const string Phrase = "businesses.profile.phrase:";
    private const string Description = "businesses.profile.description:";

    public static string Of(ProfileText text, BusinessId business) =>
        $"{(text is ProfileText.Phrase ? Phrase : Description)}{business.Value:D}";

    /// <summary>Which text of which business; none when it is a text of somebody else.</summary>
    public static (ProfileText Text, BusinessId Business)? Read(string subject) =>
        Read(subject, Phrase, ProfileText.Phrase) ?? Read(subject, Description, ProfileText.Description);

    private static (ProfileText Text, BusinessId Business)? Read(string subject, string prefix, ProfileText text) =>
        subject.StartsWith(prefix, StringComparison.Ordinal) && Guid.TryParse(subject.AsSpan(prefix.Length), out var id)
            ? (text, new BusinessId(id))
            : null;
}
