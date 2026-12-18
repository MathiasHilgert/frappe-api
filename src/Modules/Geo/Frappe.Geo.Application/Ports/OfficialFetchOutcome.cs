namespace Frappe.Geo.Application.Ports;

internal enum OfficialFetchOutcome
{
    /// <summary>The file of that year is there, and was read.</summary>
    Published,

    /// <summary>The government has not published that year yet.</summary>
    NotPublished,

    /// <summary>The source did not answer: an official year stays as it is, another one follows the rules.</summary>
    Unavailable,

    /// <summary>The country has no official file: its holidays are its rules.</summary>
    NoSource,

    /// <summary>The source answered with something that is not a holiday file of that year: the run fails.</summary>
    Unreadable,
}
