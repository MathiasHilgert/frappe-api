using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

internal static class ProfileErrors
{
    public const string UnknownLanguageCode = "businesses.profile.unknown_language";

    public static readonly Error UnknownLanguage = Error.Validation([
        new FieldError("language", UnknownLanguageCode, "The platform does not speak this language."),
    ]);

    /// <summary>The types that nobody can choose, each by its field; none when all of them are on offer.</summary>
    public static Error? UnknownTypes(TypesChosen types, Func<BusinessTypeCode, bool> isOffered)
    {
        List<FieldError> errors = [];
        if (!isOffered(types.Main))
            errors.Add(UnknownType("mainType"));

        errors.AddRange(
            types
                .Others.Index()
                .Where(type => !isOffered(type.Item))
                .Select(type => UnknownType($"otherTypes[{type.Index}]"))
        );
        return errors.Count == 0 ? null : Error.Validation(errors);
    }

    private static FieldError UnknownType(string field) =>
        new(field, BusinessTypeCode.UnknownCode, "There is no such type of business.");
}
