using Frappe.Branches.Application.Options.ListBranchOptions;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Options;

/// <summary>
/// The lists of ours, for whoever chooses from them, in their language. Only a deployment changes them, so they are read from the
/// cache. The work of a business never asks here: it reads the one it needs, as it is.
/// </summary>
internal sealed class BranchCatalogue(IBranchOptions options, ICache cache, CacheKeys keys, ICurrentLocale current)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public ValueTask<BranchOptionsResponse> ReadAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            keys.Global("branches.options", current.Reader.Value),
            NameAsync,
            Lifetime,
            cancellationToken
        );

    private async ValueTask<BranchOptionsResponse> NameAsync(CancellationToken cancellationToken)
    {
        var offered = await options.ReadAsync(cancellationToken);
        return new(
            [.. offered.Types.Select(Named)],
            [.. offered.Tags.Select(tag => new TagOption(tag.Id.Value, tag.Group, In(tag.Name)))],
            [.. offered.Moments.Select(moment => new MomentOption(moment.Id.Value, In(moment.Name)))],
            [.. offered.Reasons.Select(reason => new ReasonOption(reason.Id.Value, reason.IsForGood, In(reason.Name)))]
        );
    }

    private BranchTypeOption Named(BranchType type) =>
        new(type.Id.Value, In(type.Name), In(type.Description), type.Proposes, type.ShowsAddress, type.HasStops);

    private string In(LocalizedText text) => text.For(current.Reader, current.Locale);
}
