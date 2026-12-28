using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.Infrastructure.Codes;

/// <summary>
/// One code a minute and five an hour, counted once for every replica. When the store of the counts does not answer
/// the code is sent: the limit of each caller and the wait of each request still hold. None is sent while the address
/// waits for its wrong ones: it would be refused.
/// </summary>
internal sealed class CodeAllowance(ISharedWindows windows, IPersonalLookup lookup, ICodeFailures failures)
    : ICodeAllowance
{
    private static readonly SharedWindow[] Windows =
    [
        // A window that slides may last a little more than it says, up to two of its sixtieths. With two seconds less,
        // whoever asks at the moment they were told is never too soon.
        new(Limit: 1, EmailCode.Gap - TimeSpan.FromSeconds(2), Slides: true),
        new(Limit: 5, TimeSpan.FromHours(1), Slides: true),
    ];

    public async Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken)
    {
        if (await failures.WaitAsync(address, cancellationToken) is { } wait)
            return wait;

        // The store is not where personal data is kept: it gets a hash that only the platform can make.
        var name = $"identity:codes:{Convert.ToHexString(lookup.HashInNoTenant(Mailbox.Of(address.Value)))}";
        var answer = await windows.TakeAsync(name, Windows, cancellationToken);
        return answer is { IsTaken: false } refused ? refused.RetryAfter : null;
    }
}
