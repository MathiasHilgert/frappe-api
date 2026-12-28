using Frappe.Media.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Caching;

namespace Frappe.Media.Infrastructure;

/// <summary>
/// Counted once for every replica. When the store of the counts does not answer the picture is given: how many wait to be used
/// is still limited, and so is each caller.
/// </summary>
internal sealed class PictureAllowance(ISharedWindows windows, ICurrentPrincipal principal) : IPictureAllowance
{
    /// <summary>A menu of hundreds of dishes is loaded in a day, and nobody goes on like that every day.</summary>
    internal const int MostADay = 500;

    private static readonly SharedWindow[] OfOneBusiness = [new(MostADay, TimeSpan.FromDays(1), Slides: true)];

    public async Task<TimeSpan?> TakeAsync(CancellationToken cancellationToken)
    {
        var name = $"media:pictures:{principal.TenantId!.Value.Value:N}";
        return await windows.TakeAsync(name, OfOneBusiness, cancellationToken) is { IsTaken: false } refused
            ? refused.RetryAfter
            : null;
    }
}
