namespace Frappe.Branches.Domain.Timetables;

/// <summary>What decided whether a branch is open.</summary>
internal enum OpeningLayer
{
    /// <summary>Its business does not work now.</summary>
    Business = 0,

    /// <summary>It is not in service, or its last day passed.</summary>
    Life = 1,

    /// <summary>It does not serve in that way.</summary>
    NotOffered = 2,

    /// <summary>A pause, or an opening outside its hours.</summary>
    Live = 3,

    /// <summary>What was loaded for that date.</summary>
    Date = 4,

    /// <summary>What was loaded for some days in a row.</summary>
    Period = 5,

    /// <summary>The normal week.</summary>
    Week = 6,

    /// <summary>The stops of a food truck.</summary>
    Stop = 7,
}
