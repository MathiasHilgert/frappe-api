using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>One holiday of a calendar. Its key stays the same when its date moves.</summary>
internal sealed class Holiday
{
    private Holiday(
        HolidayCalendarId calendar,
        string key,
        DateOnly date,
        DateOnly? originalDate,
        LocalizedText name,
        string category,
        string? community,
        LocalizedText? communityName,
        bool isProvisional
    )
    {
        Calendar = calendar;
        Key = key;
        Date = date;
        OriginalDate = originalDate;
        Name = name;
        Category = category;
        Community = community;
        CommunityName = communityName;
        IsProvisional = isProvisional;
    }

    public HolidayCalendarId Calendar { get; }

    [Auditable]
    public string Key { get; }

    public DateOnly Date { get; private set; }

    public DateOnly? OriginalDate { get; private set; }

    public LocalizedText Name { get; private set; }

    [Auditable]
    public string Category { get; private set; }

    [Auditable]
    public string? Community { get; private set; }

    public LocalizedText? CommunityName { get; private set; }

    public bool IsProvisional { get; private set; }

    public static Holiday Of(HolidayCalendarId calendar, HolidayDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return new(
            calendar,
            draft.Key,
            draft.Date,
            draft.OriginalDate,
            draft.Name,
            draft.Category,
            draft.Community,
            draft.CommunityName,
            draft.IsProvisional
        );
    }

    /// <summary>Takes what the source says now; the caller tells whether the date moved.</summary>
    public void Take(HolidayDraft draft)
    {
        Date = draft.Date;
        OriginalDate = draft.OriginalDate;
        Name = draft.Name;
        Category = draft.Category;
        Community = draft.Community;
        CommunityName = draft.CommunityName;
        IsProvisional = draft.IsProvisional;
    }
}
