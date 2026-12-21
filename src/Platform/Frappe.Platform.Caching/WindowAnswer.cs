namespace Frappe.Platform.Caching;

/// <summary>Whether every window asked had one left.</summary>
/// <param name="IsTaken">Whether one was taken from each.</param>
/// <param name="RetryAfter">How long until every window has one again; zero when one was taken.</param>
public readonly record struct WindowAnswer(bool IsTaken, TimeSpan RetryAfter);
