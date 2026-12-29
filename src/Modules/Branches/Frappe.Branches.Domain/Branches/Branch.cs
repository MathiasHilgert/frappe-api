using Frappe.Branches.Domain.Branches.Events;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

/// <summary>
/// A place where a business serves: what it is, where, and how it lives. It is of one business from its birth to its end.
/// Everything about its time is in its schedule.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class Branch : AggregateRoot<BranchId>
{
    private readonly List<Service> _offers = [];
    private readonly List<TagCode> _tags = [];

    private Branch(
        BranchId id,
        BranchName name,
        string foldedName,
        BranchTypeCode type,
        CountryCode country,
        LocalityCode locality,
        CurrencyCode currency,
        Locale language,
        bool isAddressPublic
    )
        : base(id)
    {
        Name = name;
        FoldedName = foldedName;
        Type = type;
        Country = country;
        Locality = locality;
        Currency = currency;
        Language = language;
        IsAddressPublic = isAddressPublic;
    }

    public BranchName Name { get; private set; }

    /// <summary>What tells whether another branch has the same name.</summary>
    [NotAudited("It repeats the name, which is audited.")]
    public string FoldedName { get; private set; }

    /// <summary>It informs, and changing it changes nothing else.</summary>
    public BranchTypeCode Type { get; private set; }

    /// <summary>The ways it serves, in their order.</summary>
    public IReadOnlyList<Service> Offers => _offers;

    public CountryCode Country { get; private set; }

    public LocalityCode Locality { get; private set; }

    /// <summary>Whether others see more of its address than its city.</summary>
    public bool IsAddressPublic { get; private set; }

    public CurrencyCode Currency { get; private set; }

    /// <summary>The one it writes in, born as the one of its business.</summary>
    public Locale Language { get; private set; }

    /// <summary>What it says it has. What is not here was not said, and is not told as missing.</summary>
    public IReadOnlyList<TagCode> Tags => _tags;

    public DateTimeOffset? LaunchedAt { get; private set; }

    /// <summary>The first time it was put in service. It is never taken back: it says that the branch has a history.</summary>
    public DateTimeOffset? FirstLaunchedAt { get; private set; }

    public DateOnly? LastDay { get; private set; }

    public ClosingReasonCode? ClosingReason { get; private set; }

    public DateTimeOffset? ClosedForGoodAt { get; private set; }

    public BranchLife Life => new(LaunchedAt, LastDay, ClosedForGoodAt);

    /// <summary>In preparation: only its owners see it, until they put it in service.</summary>
    public static Branch Create(BranchId id, BranchDraft draft, DateTimeOffset now)
    {
        var branch = new Branch(
            id,
            draft.Name,
            draft.Name.Folded,
            draft.Type,
            draft.Country,
            draft.Locality,
            draft.Currency,
            draft.Language,
            draft.IsAddressPublic
        );
        branch._offers.AddRange(draft.Offers.Distinct().Order());
        branch.Raise(new BranchCreated(id, now));
        return branch;
    }

    /// <summary>
    /// Changes what is said and leaves the rest. Saying the same again changes nothing, and nobody hears of it.
    /// </summary>
    public Result Edit(BranchChanges changes, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (Life.State is BranchState.InService && changes.Offers is { Count: 0 })
            return BranchErrors.RequiredInService;

        var isChanged = false;
        Name = Take(Name, changes.Name ?? Name);
        FoldedName = Name.Folded;
        Type = Take(Type, changes.Type ?? Type);
        Currency = Take(Currency, changes.Currency ?? Currency);
        Language = Take(Language, changes.Language ?? Language);
        isChanged |= Fill(_offers, changes.Offers?.Distinct().Order());
        isChanged |= Fill(_tags, changes.Tags?.Distinct());
        if (isChanged)
            Raise(new BranchChanged(Id, now));

        return Result.Success;

        T Take<T>(T before, T after)
        {
            isChanged |= !EqualityComparer<T>.Default.Equals(before, after);
            return after;
        }
    }

    /// <summary>Only one that never worked goes away: nothing is lost with it.</summary>
    public Result Delete(DateTimeOffset now)
    {
        if (FirstLaunchedAt is not null)
            return BranchErrors.WasInService;

        Raise(new BranchDeleted(Id, now));
        return Result.Success;
    }

    /// <summary>Puts these in place of the ones there are; none to leave them. It says whether anything changed.</summary>
    private static bool Fill<T>(List<T> kept, IEnumerable<T>? given)
    {
        if (given is null)
            return false;

        T[] next = [.. given];
        if (kept.SequenceEqual(next))
            return false;

        kept.Clear();
        kept.AddRange(next);
        return true;
    }
}
