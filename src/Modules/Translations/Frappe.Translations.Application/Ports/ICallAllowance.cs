using Frappe.Translations.Application.Texts;

namespace Frappe.Translations.Application.Ports;

/// <summary>
/// How many calls the provider takes in a while, counted once for every process. Past that it refuses them all for as
/// long, so nobody asks when there is no room.
/// </summary>
internal interface ICallAllowance
{
    /// <summary>Takes one call. Answers how long to wait when there is none left, and nothing when it was taken.</summary>
    ValueTask<TimeSpan?> TakeAsync(Haste haste, CancellationToken cancellationToken);
}
