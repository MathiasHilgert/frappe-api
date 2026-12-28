using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.Infrastructure.Codes;

/// <summary>
/// Twenty in a day, counted once for every replica: what four codes stand. At that pace a year of guessing finds one
/// code of a million less than once in a hundred. When the store of the counts does not answer nobody is stopped here:
/// the tries of each code still hold.
/// </summary>
internal sealed class CodeFailures(ISharedWindows windows, IPersonalLookup lookup) : ICodeFailures
{
    private static readonly SharedWindow[] Windows = [new(Limit: 20, TimeSpan.FromDays(1), Slides: true)];

    public async Task<TimeSpan?> CountAsync(Email address, CancellationToken cancellationToken)
    {
        var answer = await windows.TakeAsync(Name(address), Windows, cancellationToken);
        return answer is { IsTaken: false } refused ? refused.RetryAfter : null;
    }

    public Task<TimeSpan?> WaitAsync(Email address, CancellationToken cancellationToken) =>
        windows.WaitAsync(Name(address), Windows, cancellationToken).AsTask();

    public Task ForgetAsync(Email address, CancellationToken cancellationToken) =>
        windows.ForgetAsync(Name(address), Windows, cancellationToken).AsTask();

    // The store is not where personal data is kept: it gets a hash that only the platform can make.
    private string Name(Email address) =>
        $"identity:code-failures:{Convert.ToHexString(lookup.HashInNoTenant(Mailbox.Of(address.Value)))}";
}
