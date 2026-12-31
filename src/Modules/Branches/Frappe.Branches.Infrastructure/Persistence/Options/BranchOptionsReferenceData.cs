using System.Text.Json;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

/// <summary>
/// Brings the four lists to what <c>branch-options.json</c> says, in its order. Changing one is changing that file.
/// </summary>
internal sealed class BranchOptionsReferenceData : IReferenceData<BranchesDbContext>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>What the file says.</summary>
    public static async Task<ListedOptions> ReadAsync(CancellationToken cancellationToken)
    {
        await using var file = typeof(BranchOptionsReferenceData).Assembly.GetManifestResourceStream(
            "branch-options.json"
        )!;
        return (await JsonSerializer.DeserializeAsync<ListedOptions>(file, Json, cancellationToken))!;
    }

    public async Task LoadAsync(BranchesDbContext context, CancellationToken cancellationToken)
    {
        var listed = await ReadAsync(cancellationToken);
        await LoadAsync(
            context.Types,
            listed.Types,
            one => BranchTypeCode.Create(one.Code).Value,
            (code, one, position) => BranchType.List(code, Read(one), position),
            (type, one, position) => type.Become(Read(one), position),
            cancellationToken
        );
        var groups = listed.TagGroups.ToDictionary(
            group => group.Code,
            group => Read(group.Name),
            StringComparer.Ordinal
        );
        await LoadAsync(
            context.Tags,
            listed.Tags,
            one => TagCode.Create(one.Code).Value,
            (code, one, position) => Tag.List(code, Read(one.Name), position, one.Group, groups[one.Group]),
            (tag, one, position) => tag.Become(Read(one.Name), position, one.Group, groups[one.Group]),
            cancellationToken
        );

        // The ones that left the file are read by whoever chose them, with the group they had.
        foreach (var tag in context.Tags.Local.Where(tag => tag.IsRetired && groups.ContainsKey(tag.Group)))
            tag.NameGroup(groups[tag.Group]);

        await LoadAsync(
            context.Moments,
            listed.Moments,
            one => MomentCode.Create(one.Code).Value,
            (code, one, position) => DayMoment.List(code, Read(one.Name), position),
            (moment, one, position) => moment.Become(Read(one.Name), position),
            cancellationToken
        );
        await LoadAsync(
            context.Reasons,
            listed.Reasons,
            one => ClosingReasonCode.Create(one.Code).Value,
            (code, one, position) => ClosingReason.List(code, Read(one.Name), position, one.IsForGood),
            (reason, one, position) => reason.Become(Read(one.Name), position, one.IsForGood),
            cancellationToken
        );
    }

    /// <summary>
    /// One list: what is new comes in, what is there takes what the file says, and what left it is retired.
    /// </summary>
    private static async Task LoadAsync<TOption, TCode, TListed>(
        DbSet<TOption> options,
        IReadOnlyList<TListed> listed,
        Func<TListed, TCode> codeOf,
        Func<TCode, TListed, int, TOption> list,
        Action<TOption, TListed, int> become,
        CancellationToken cancellationToken
    )
        where TOption : Option<TCode>
        where TCode : struct, IEquatable<TCode>
    {
        var stored = await options.ToDictionaryAsync(option => option.Id, cancellationToken);
        foreach (var (position, one) in listed.Index())
        {
            var code = codeOf(one);
            if (stored.Remove(code, out var option))
                become(option, one, position);
            else
                options.Add(list(code, one, position));
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }

    private static LocalizedText Read(IReadOnlyDictionary<string, string> text) => LocalizedText.Create(text).Value;

    private static ListedBranchType Read(ListedOptions.ListedType listed) =>
        new(
            Read(listed.Name),
            Read(listed.Description),
            [.. listed.Proposes.Select(code => ServiceCode.Create(code).Value)],
            listed.ShowsAddress,
            listed.HasStops
        );
}
