using Frappe.Branches.Domain.Options;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

internal static class BranchErrors
{
    public const string NotFoundCode = "branches.branch.not_found";
    public const string NameTakenCode = "branches.branch.name_taken";
    public const string LimitReachedCode = "branches.branch.limit_reached";
    public const string UnknownLanguageCode = "branches.branch.unknown_language";
    public const string NeedsConversionCode = "branches.type.needs_conversion";
    public const string WasInServiceCode = "branches.branch.was_in_service";
    public const string RequiredInServiceCode = "branches.branch.required_in_service";
    public const string TooManyTagsCode = "branches.tag.too_many";

    /// <summary>More than there are to choose: a list that is longer is not looked into.</summary>
    public const int MaxTags = 50;

    /// <summary>Whatever its case and its accents. One that is closed for good leaves its name to another.</summary>
    public static readonly Error NameTaken = Error.Conflict(
        NameTakenCode,
        "Another branch of the business has that name."
    );

    /// <summary>It has a history: it is closed, and it stays.</summary>
    public static readonly Error WasInService = Error.BusinessRule(
        WasInServiceCode,
        "The branch worked once, so it is closed for good and not deleted."
    );

    /// <summary>One that works keeps what it needed to start.</summary>
    public static readonly Error RequiredInService = Error.BusinessRule(
        RequiredInServiceCode,
        "A branch in service keeps an address, hours, a contact and a way of serving."
    );

    public static readonly Error UnknownLanguage = Error.Validation(
        UnknownLanguageCode,
        "The platform does not speak this language."
    );

    public static readonly Error TooManyTags = Error.Validation(
        TooManyTagsCode,
        $"A branch says up to {MaxTags} tags."
    );

    /// <summary>One has stops and the other an address and hours, so changing it asks for what the other needs.</summary>
    public static readonly Error NeedsConversion = Error.BusinessRule(
        NeedsConversionCode,
        "A branch becomes a food truck, or stops being one, by its conversion."
    );

    /// <summary>It says the same of one that does not exist and of one of another business.</summary>
    public static Error NotFound(BranchId id) => Error.NotFound(NotFoundCode, $"Branch {id.Value} was not found.");

    public static Error LimitReached(int limit) =>
        Error.BusinessRule(
            LimitReachedCode,
            $"The business has {limit} branches, which is as many as it may. One closed for good does not count."
        );

    /// <summary>Everything wrong with a request at once, each under its field; none when nothing is.</summary>
    public static Error? Together(params ReadOnlySpan<(string Field, Error? Error)> found)
    {
        List<FieldError> errors = [];
        foreach (var (field, error) in found)
        {
            if (error is not null)
                errors.Add(new(field, error.Code, error.Message));
        }

        return errors.Count == 0 ? null : Error.Validation(errors);
    }

    /// <summary>The tags that nobody can choose, each by its place; none when all of them are on offer.</summary>
    public static Error? UnknownTags(IEnumerable<TagCode> tags, Func<TagCode, bool> isKnown)
    {
        FieldError[] errors =
        [
            .. tags.Index()
                .Where(tag => !isKnown(tag.Item))
                .Select(tag => new FieldError($"tags[{tag.Index}]", TagCode.UnknownCode, TagCode.Unknown.Message)),
        ];
        return errors.Length == 0 ? null : Error.Validation(errors);
    }
}
