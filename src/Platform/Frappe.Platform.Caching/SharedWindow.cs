namespace Frappe.Platform.Caching;

/// <summary>A window of time and how many it lets through.</summary>
/// <param name="Limit">How many the window lets through.</param>
/// <param name="Length">How long the window is.</param>
/// <param name="Slides">
/// Whether the window is the last <paramref name="Length"/>, wherever the clock is: no stretch of that length lets
/// through more than the limit. When it does not slide it starts again with the calendar, counted from the start of
/// time in UTC, so a day is a day of the calendar.
/// </param>
public sealed record SharedWindow(int Limit, TimeSpan Length, bool Slides);
