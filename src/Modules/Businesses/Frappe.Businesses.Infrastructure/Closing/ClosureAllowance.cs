using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Caching;

namespace Frappe.Businesses.Infrastructure.Closing;

/// <summary>
/// Five a day for each business, counted once for every replica. When the store of the counts does not answer the business is
/// closed: the limit of each caller still holds.
/// </summary>
internal sealed class ClosureAllowance(ISharedWindows windows) : IClosureAllowance
{
    private static readonly SharedWindow[] OfOneBusiness = [new(Limit: 5, TimeSpan.FromDays(1), Slides: true)];

    public async Task<TimeSpan?> TakeAsync(BusinessId business, CancellationToken cancellationToken)
    {
        var name = $"businesses:closures:{business.Value:N}";
        return await windows.TakeAsync(name, OfOneBusiness, cancellationToken) is { IsTaken: false } refused
            ? refused.RetryAfter
            : null;
    }
}
