using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.Infrastructure.Codes;

/// <summary>
/// One code a minute and five an hour, counted once for every replica. When the store of the counts does not answer
/// the code is sent: the limit of each caller and the wait of each request still hold.
/// </summary>
internal sealed class CodeAllowance(ISharedWindows windows, IPersonalLookup lookup) : ICodeAllowance
{
    private static readonly SharedWindow[] Windows =
    [
        // A window that slides may last one part in sixty more than it says. With a second less, whoever asks at the
        // moment they were told is never too soon.
        new(Limit: 1, EmailCode.Gap - TimeSpan.FromSeconds(1), Slides: true),
        new(Limit: 5, TimeSpan.FromHours(1), Slides: true),
    ];

    public async Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);

        // The store is not where personal data is kept: it gets a hash that only the platform can make.
        var name = $"identity:codes:{Convert.ToHexString(lookup.HashInNoTenant(address.Value))}";
        var answer = await windows.TakeAsync(name, Windows, cancellationToken);
        return answer is { IsTaken: false } refused ? refused.RetryAfter : null;
    }
}
