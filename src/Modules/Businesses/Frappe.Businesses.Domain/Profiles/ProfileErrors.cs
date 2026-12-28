using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

internal static class ProfileErrors
{
    public const string UnknownLanguageCode = "businesses.profile.unknown_language";

    public const string NoTextCode = "businesses.profile.no_text";

    public const string UnknownTextCode = "businesses.profile.unknown_text";

    public const string TooManyLanguagesCode = "businesses.profile.too_many_languages";

    /// <summary>More than there will be: a list that is longer is not looked into.</summary>
    public const int MaxTurnedOff = 50;

    /// <summary>The business says nothing there, so there is nothing to translate.</summary>
    public static readonly Error NoText = Error.NotFound(NoTextCode, "The business has not written that text.");

    /// <summary>The address names something else of the profile, or nothing.</summary>
    public static readonly Error UnknownText = Error.NotFound(
        UnknownTextCode,
        "A profile has no text of that name: it has a phrase and a description."
    );

    public static readonly Error TooManyLanguages = Error.Validation(
        TooManyLanguagesCode,
        $"Up to {MaxTurnedOff} languages are turned off."
    );

    public static readonly Error UnknownLanguage = Error.Validation([
        new FieldError("language", UnknownLanguageCode, "The platform does not speak this language."),
    ]);

    public static readonly Error UnreadLanguage = Error.Validation([UnreadIn("language")]);

    /// <summary>What is wrong with the types together, once the ones that stay are among them.</summary>
    public static Error Types(Error error) => Error.Validation([new("otherTypes", error.Code, error.Message)]);

    /// <summary>The languages that nobody reads a text in, each by its place in the list.</summary>
    public static Error? UnreadLanguages(IEnumerable<Locale> languages, Func<Locale, bool> isRead)
    {
        FieldError[] errors =
        [
            .. languages
                .Index()
                .Where(language => !isRead(language.Item))
                .Select(language => UnreadIn($"turnedOff[{language.Index}]")),
        ];
        return errors.Length == 0 ? null : Error.Validation(errors);
    }

    /// <summary>Everything wrong with a request at once; none when nothing is.</summary>
    public static Error? Together(params ReadOnlySpan<Error?> found)
    {
        List<FieldError> errors = [];
        foreach (var one in found)
            errors.AddRange(one?.FieldErrors ?? []);

        return errors.Count == 0 ? null : Error.Validation(errors);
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

    private static FieldError UnreadIn(string field) =>
        new(
            field,
            UnknownLanguageCode,
            "Nobody reads a text in this language: whoever speaks the one of a country may read the general one."
        );

    private static FieldError UnknownType(string field) =>
        new(field, BusinessTypeCode.UnknownCode, "There is no such type of business.");
}
