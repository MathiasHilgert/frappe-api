namespace Frappe.Businesses.Application.Mails;

/// <summary>
/// The day it is everywhere, or the one before, when something expires. Nobody knows where whoever reads a mail is, and
/// whoever is told a later day than the true one comes too late.
/// </summary>
internal static class LastSafeDay
{
    public static DateOnly Of(DateTimeOffset expiresAt) =>
        DateOnly.FromDateTime(expiresAt.ToOffset(TimeSpan.FromHours(-12)).DateTime);
}
