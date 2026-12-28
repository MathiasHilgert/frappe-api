using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Presentation.Profiles;

/// <summary>What each text is called in an address, which is the name of its field.</summary>
internal static class ProfileTextNames
{
    public static ProfileText? Find(string name) =>
        name switch
        {
            "phrase" => ProfileText.Phrase,
            "description" => ProfileText.Description,
            _ => null,
        };
}
