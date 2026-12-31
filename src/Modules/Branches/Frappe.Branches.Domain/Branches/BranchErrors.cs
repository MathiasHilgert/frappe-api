using System.Globalization;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

internal static class BranchErrors
{
    public const string NotFoundCode = "branches.branch.not_found";
    public const string NameTakenCode = "branches.branch.name_taken";
    public const string LimitReachedCode = "branches.branch.limit_reached";
    public const string UnknownLanguageCode = "branches.branch.unknown_language";
    public const string NothingToConvertCode = "branches.type.nothing_to_convert";
    public const string StopsAreLostCode = "branches.branch.stops_are_lost";
    public const string PlaceIsLostCode = "branches.branch.place_is_lost";
    public const string ScheduleChangedCode = "branches.schedule.changed";
    public const string NeededToConvertCode = "branches.branch.needed_to_convert";
    public const string NeedsConversionCode = "branches.type.needs_conversion";
    public const string WasInServiceCode = "branches.branch.was_in_service";
    public const string RequiredInServiceCode = "branches.branch.required_in_service";
    public const string ClosedForGoodCode = "branches.branch.closed_for_good";
    public const string InServiceCode = "branches.branch.in_service";
    public const string NotInServiceCode = "branches.branch.not_in_service";
    public const string NotReadyCode = "branches.branch.not_ready";
    public const string NotClosedCode = "branches.branch.not_closed";
    public const string LastDayPassedCode = "branches.last_day.passed";
    public const string LastDayTooFarCode = "branches.last_day.too_far";
    public const string OtherCountryCode = "branches.branch.other_country";
    public const string PointIsFarCode = "branches.branch.point_is_far";
    public const string PointIsAnotherPlaceCode = "branches.branch.point_is_another_place";
    public const string NoAddressCode = "branches.address.missing";
    public const string AddressSourceUnknownCode = "branches.address.source_unknown";
    public const string HasStopsCode = "branches.address.has_stops";
    public const string NoDescriptionCode = "branches.description.missing";
    public const string UnreadLanguageCode = "branches.description.unread_language";
    public const string TooManyLanguagesCode = "branches.description.too_many_languages";
    public const string TypeOrCopyCode = "branches.branch.type_or_copy";
    public const string CopiedNotFoundCode = "branches.branch.copied_not_found";
    public const string TooManyTagsCode = "branches.tag.too_many";

    /// <summary>More than there are to choose: a list that is longer is not looked into.</summary>
    public const int MaxTags = 50;

    /// <summary>More than the languages there are: a list that is longer is not looked into.</summary>
    public const int MaxTurnedOff = 100;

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

    /// <summary>What it was stays as it was.</summary>
    public static readonly Error ClosedForGood = Error.BusinessRule(
        ClosedForGoodCode,
        "The branch is closed for good, so it is only looked at. Open it again to change it."
    );

    public static readonly Error InService = Error.BusinessRule(
        InServiceCode,
        "The branch works, or did: this is for one that is in preparation."
    );

    public static readonly Error NotInService = Error.BusinessRule(NotInServiceCode, "The branch is not in service.");

    public static readonly Error NotClosed = Error.BusinessRule(NotClosedCode, "The branch is not closed for good.");

    public static readonly Error LastDayPassed = Error.BusinessRule(
        LastDayPassedCode,
        "The last day is today or later."
    );

    public static readonly Error LastDayTooFar = Error.BusinessRule(
        LastDayTooFarCode,
        $"The last day is within {Branch.MonthsAhead} months."
    );

    /// <summary>One that works keeps what it needed to start.</summary>
    public static readonly Error RequiredInService = Error.BusinessRule(
        RequiredInServiceCode,
        "A branch in service keeps an address, hours, a contact and a way of serving."
    );

    public static readonly Error OtherCountry = Error.BusinessRule(
        OtherCountryCode,
        "A branch stays in its country: create another one there."
    );

    public static readonly Error AddressSourceUnknown = Error.Validation(
        AddressSourceUnknownCode,
        "An address was found by search or byHand, and only one of them."
    );

    public static readonly Error NoAddress = Error.BusinessRule(NoAddressCode, "The branch has no address yet.");

    /// <summary>Nobody moves a branch by its map without the password, nor without telling its owners.</summary>
    public static readonly Error PointIsAnotherPlace = Error.BusinessRule(
        PointIsAnotherPlaceCode,
        "A point is corrected up to 300 metres from where it was put. Further, or with none before, say the address again."
    );

    /// <summary>What goes from place to place says its places one by one.</summary>
    public static readonly Error HasStops = Error.BusinessRule(HasStopsCode, "A food truck has stops, and no address.");

    public static readonly Error UnknownLanguage = Error.Validation(
        UnknownLanguageCode,
        "The platform does not speak this language."
    );

    /// <summary>What it tells then is of its business, which is where it is translated.</summary>
    public static readonly Error NoDescription = Error.NotFound(
        NoDescriptionCode,
        "The branch tells nothing of its own."
    );

    public static readonly Error UnreadLanguage = Error.Validation(
        UnreadLanguageCode,
        "Nobody reads the platform in this language."
    );

    public static readonly Error TooManyLanguages = Error.Validation(
        TooManyLanguagesCode,
        $"Up to {MaxTurnedOff} languages are turned off."
    );

    /// <summary>One that is copied brings its type.</summary>
    public static readonly Error TypeOrCopy = Error.Validation(
        TypeOrCopyCode,
        "Say the type of the branch, or the branch it is copied from, and only one of them."
    );

    /// <summary>It says the same of one of another business.</summary>
    public static readonly Error CopiedNotFound = Error.Validation(
        CopiedNotFoundCode,
        "There is no such branch in the business."
    );

    public static readonly Error TooManyTags = Error.Validation(
        TooManyTagsCode,
        $"A branch says up to {MaxTags} tags."
    );

    /// <summary>
    /// One has stops and the other an address and hours, so changing it asks for what the other needs.
    /// </summary>
    public static readonly Error NeedsConversion = Error.BusinessRule(
        NeedsConversionCode,
        "A branch becomes a food truck, or stops being one, by its conversion."
    );

    public static readonly Error NothingToConvert = Error.BusinessRule(
        NothingToConvertCode,
        "It would go on being a food truck, or not being one: its type is changed with the rest of what it is."
    );

    /// <summary>Whoever is told how many stops are lost was told of the ones there were then.</summary>
    public static readonly Error ScheduleChanged = Error.Conflict(
        ScheduleChangedCode,
        "Its schedule is at another version than expectedScheduleVersion: read the branch again."
    );

    public static readonly Error NeededToConvert = Error.Validation(
        NeededToConvertCode,
        "A food truck begins with a stop, and what stops being one with an address and hours. Nothing else is said."
    );

    /// <summary>It says the same of one that does not exist and of one of another business.</summary>
    public static Error NotFound(BranchId id) => Error.NotFound(NotFoundCode, $"Branch {id.Value} was not found.");

    /// <summary>It is told and not refused: whoever sends it again and confirms it knows better.</summary>
    public static Error PointIsFar(double kilometres) =>
        Error.BusinessRule(
            PointIsFarCode,
            string.Create(
                CultureInfo.InvariantCulture,
                $"The point is {Math.Round(kilometres)} km away from the city. Send it again with confirmsDistance if it is right."
            )
        );

    /// <summary>What <c>missing</c> says in the read of the branch.</summary>
    public static Error NotReady(IEnumerable<Missing> missing) =>
        Error.BusinessRule(
            NotReadyCode,
            $"The branch lacks this to be put in service: {string.Join(", ", missing.Select(Word))}."
        );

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

    /// <summary>The languages nobody reads, each by its place; none when somebody reads them all.</summary>
    public static Error? UnreadLanguages(IEnumerable<Locale> languages, Func<Locale, bool> isRead)
    {
        FieldError[] errors =
        [
            .. languages
                .Index()
                .Where(language => !isRead(language.Item))
                .Select(language => new FieldError(
                    $"turnedOff[{language.Index}]",
                    UnreadLanguageCode,
                    UnreadLanguage.Message
                )),
        ];
        return errors.Length == 0 ? null : Error.Validation(errors);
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

    /// <summary>Somebody confirms it, because nothing brings it back. None when it has nothing to lose.</summary>
    /// <param name="hasAddress">Whether it is somewhere.</param>
    /// <param name="hours">What it has loaded.</param>
    public static Error? PlaceIsLost(bool hasAddress, LostHours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        string[] lost =
        [
            .. hasAddress ? ["its address"] : Array.Empty<string>(),
            .. hours.Week ? ["its hours"] : Array.Empty<string>(),
            .. hours.NextWeek ? ["its next hours"] : Array.Empty<string>(),
            .. Counted(hours.Dates, "special date"),
            .. Counted(hours.Periods, "period"),
        ];
        if (lost.Length == 0)
            return null;

        return Error.BusinessRule(
            PlaceIsLostCode,
            $"It loses {string.Join(", ", lost)}. Send it again with confirms if it is right."
        );

        static string[] Counted(int count, string what) =>
            count == 0 ? [] : [$"{count} {what}{(count == 1 ? string.Empty : "s")} with hours of their own"];
    }

    /// <summary>Somebody confirms it, because nothing brings them back.</summary>
    /// <param name="stops">How many it still goes to.</param>
    public static Error StopsAreLost(int stops) =>
        Error.BusinessRule(
            StopsAreLostCode,
            $"It loses {(stops == 1 ? "the stop" : $"the {stops} stops")} it still goes to. Send it again with confirms if it is right."
        );

    /// <summary>As the API writes it.</summary>
    private static string Word(Missing missing) =>
        missing switch
        {
            Missing.Address => "address",
            Missing.Hours => "hours",
            Missing.Stops => "stops",
            Missing.Contact => "contact",
            Missing.Offers => "offers",
            _ => throw new ArgumentOutOfRangeException(nameof(missing), missing, "It has no word."),
        };
}
