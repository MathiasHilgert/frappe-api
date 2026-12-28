using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

internal static class ProfileErrors
{
    public const string UnknownLanguageCode = "businesses.profile.unknown_language";

    public const string NoTextCode = "businesses.profile.no_text";

    /// <summary>The business says nothing there, so there is nothing to translate.</summary>
    public static readonly Error NoText = Error.NotFound(NoTextCode, "The business has not written that text.");

    public static readonly Error UnknownLanguage = Error.Validation([
        new FieldError("language", UnknownLanguageCode, "The platform does not speak this language."),
    ]);

    /// <summary>What is wrong with the types together, once the ones that stay are among them.</summary>
    public static Error Types(Error error) => Error.Validation([new("otherTypes", error.Code, error.Message)]);

    /// <summary>The languages that the platform does not speak, each by its place in the list.</summary>
    public static Error? UnknownLanguages(IEnumerable<Locale> languages, Func<Locale, bool> isKnown)
    {
        FieldError[] errors =
        [
            .. languages
                .Index()
                .Where(language => !isKnown(language.Item))
                .Select(language => new FieldError(
                    $"turnedOff[{language.Index}]",
                    UnknownLanguageCode,
                    "The platform does not speak this language."
                )),
        ];
        return errors.Length == 0 ? null : Error.Validation(errors);
    }

    /// <summary>The types that nobody can choose, each by its field; none when all of them are on offer.</summary>
    public static Error? UnknownTypes(
        BusinessTypeCode main,
        IReadOnlyList<BusinessTypeCode> others,
        Func<BusinessTypeCode, bool> isOffered
    )
    {
        List<FieldError> errors = [];
        if (!isOffered(main))
            errors.Add(UnknownType("mainType"));

        errors.AddRange(
            others.Index().Where(type => !isOffered(type.Item)).Select(type => UnknownType($"otherTypes[{type.Index}]"))
        );
        return errors.Count == 0 ? null : Error.Validation(errors);
    }

    private static FieldError UnknownType(string field) =>
        new(field, BusinessTypeCode.UnknownCode, "There is no such type of business.");
}
