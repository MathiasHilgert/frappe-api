using Frappe.Platform.Caching;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;
using Microsoft.Extensions.Options;

namespace Frappe.Translations.Infrastructure.DeepL;

/// <summary>
/// The calls DeepL takes, in a window every process shares. What can wait leaves a fifth of it to whoever is waiting.
/// When the store does not answer nobody is held: DeepL says it itself then.
/// </summary>
internal sealed class DeepLAllowance(ISharedWindows windows, IOptions<DeepLOptions> options) : ICallAllowance
{
    private const string Name = "translations.deepl";

    public async ValueTask<TimeSpan?> TakeAsync(Haste haste, CancellationToken cancellationToken)
    {
        var most = options.Value.Calls;
        var limit = haste == Haste.Now ? most : Math.Max(1, most * 4 / 5);
        var answer = await windows.TakeAsync(
            Name,
            [new SharedWindow(limit, options.Value.CallsWindow, Slides: true)],
            cancellationToken
        );
        return answer is { IsTaken: false } full ? full.RetryAfter : null;
    }
}
