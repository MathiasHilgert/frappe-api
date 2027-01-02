using Frappe.Branches.Application.Options.ListBranchOptions;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Options;

/// <summary>
/// The lists of ours, for whoever chooses from them, in their language. Only a deployment changes them, so they are
/// read from the cache. The work of a business never asks here: it reads the one it needs, as it is.
/// </summary>
internal sealed class BranchCatalogue(IBranchOptions options, ICache cache, CacheKeys keys, ICurrentLocale current)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public ValueTask<BranchOptionsResponse> ReadAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            keys.Global("branches.options.grouped", current.Reader.Value),
            NameAsync,
            Lifetime,
            cancellationToken
        );

    private async ValueTask<BranchOptionsResponse> NameAsync(CancellationToken cancellationToken)
    {
        var all = await options.ReadAsync(cancellationToken);
        var groups = all.TagGroups.ToDictionary(group => group.Id, group => In(group.Name));
        return new(
            [.. all.Types.Select(Named)],
            [
                .. all.Tags.Select(tag => new TagOption(
                    tag.Id.Value,
                    tag.Group.Value,
                    groups[tag.Group],
                    In(tag.Name),
                    tag.IsRetired
                )),
            ],
            [.. all.Moments.Select(moment => new MomentOption(moment.Id.Value, In(moment.Name), moment.IsRetired))],
            [
                .. all.Reasons.Select(reason => new ReasonOption(
                    reason.Id.Value,
                    reason.IsForGood,
                    In(reason.Name),
                    reason.IsRetired
                )),
            ]
        );
    }

    private BranchTypeOption Named(BranchType type) =>
        new(
            type.Id.Value,
            In(type.Name),
            In(type.Description),
            type.Proposes,
            type.ShowsAddress,
            type.HasStops,
            type.IsRetired
        );

    private string In(LocalizedText text) => text.For(current.Reader, current.Locale);
}
