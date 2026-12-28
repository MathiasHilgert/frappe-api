using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Caching;

namespace Frappe.Businesses.Infrastructure.Transfers;

/// <summary>
/// Five a day to each person, counted once for every replica. When the store of the counts does not answer the offer is made:
/// the limit of each caller still holds.
/// </summary>
internal sealed class OfferAllowance(ISharedWindows windows) : IOfferAllowance
{
    private static readonly SharedWindow[] ToOnePerson = [new(Limit: 5, TimeSpan.FromDays(1), Slides: true)];

    public async Task<TimeSpan?> TakeAsync(PersonId by, PersonId to, CancellationToken cancellationToken)
    {
        var name = $"businesses:transfers:{by.Value:N}:{to.Value:N}";
        return await windows.TakeAsync(name, ToOnePerson, cancellationToken) is { IsTaken: false } refused
            ? refused.RetryAfter
            : null;
    }
}
