using Frappe.Branches.Domain.Branches.Events;
using Frappe.Branches.Domain.Contacts;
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

    /// <summary>The area it says it is in.</summary>
    public Neighbourhood? Neighbourhood { get; private set; }

    /// <summary>None in preparation, until somebody gives it one, and for a food truck.</summary>
    public Address? Address { get; private set; }

    public CurrencyCode Currency { get; private set; }

    /// <summary>The one it writes in, born as the one of its business.</summary>
    public Locale Language { get; private set; }

    /// <summary>What it says it has. What is not here was not said, and is not told as missing.</summary>
    public IReadOnlyList<TagCode> Tags => _tags;

    /// <summary>Its own ones. What it does not say is the one of its business.</summary>
    public PhoneNumber? Phone { get; private set; }

    public PhoneNumber? Whatsapp { get; private set; }

    public ContactEmail? Email { get; private set; }

    public Website? Website { get; private set; }

    public InstagramUser? Instagram { get; private set; }

    public FacebookUser? Facebook { get; private set; }

    public TikTokUser? Tiktok { get; private set; }

    public XUser? X { get; private set; }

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
        if (changes.TouchTheAddress && Address is null)
            return BranchErrors.NoAddress;

        if (Life.State is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (Life.State is BranchState.InService && changes.Offers is { Count: 0 })
            return BranchErrors.RequiredInService;

        var isChanged = false;
        Name = Take(Name, changes.Name ?? Name);
        FoldedName = Name.Folded;
        Type = Take(Type, changes.Type ?? Type);
        Currency = Take(Currency, changes.Currency ?? Currency);
        Language = Take(Language, changes.Language ?? Language);
        Neighbourhood = Take(Neighbourhood, changes.Neighbourhood.Over(Neighbourhood));
        Address = Take(Address, Address?.With(changes.Unit, changes.Floor, changes.InsideOf));
        Phone = Take(Phone, changes.Contact.Phone.Over(Phone));
        Whatsapp = Take(Whatsapp, changes.Contact.Whatsapp.Over(Whatsapp));
        Email = Take(Email, changes.Contact.Email.Over(Email));
        Website = Take(Website, changes.Contact.Website.Over(Website));
        Instagram = Take(Instagram, changes.Contact.Instagram.Over(Instagram));
        Facebook = Take(Facebook, changes.Contact.Facebook.Over(Facebook));
        Tiktok = Take(Tiktok, changes.Contact.Tiktok.Over(Tiktok));
        X = Take(X, changes.Contact.X.Over(X));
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

    /// <summary>Whether it is in preparation, which is when its address is said and corrected.</summary>
    public Result MayBePut() => Life.State is BranchState.InPreparation ? Result.Success : BranchErrors.InService;

    /// <summary>Whether it works, so another address is a move.</summary>
    public Result MayMove() => Life.State is BranchState.InService ? Result.Success : BranchErrors.NotInService;

    /// <summary>Puts one in preparation somewhere. Whether others see it does not change.</summary>
    public Result SetAddress(Address address, LocalityCode locality, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(address);
        var may = MayBePut();
        if (may.IsFailure)
            return may;

        if (Address == address && Locality == locality)
            return Result.Success;

        (Address, Locality) = (address, locality);
        Raise(new AddressSet(Id, address.FoundBy, now));
        return Result.Success;
    }

    /// <summary>
    /// Takes one that works to another place. It is the same branch, with its history and its hours, and one that hid where it
    /// was goes on hiding it.
    /// </summary>
    public Result Relocate(Address address, LocalityCode locality, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(address);
        var may = MayMove();
        if (may.IsFailure)
            return may;

        if (Address == address && Locality == locality)
            return Result.Success;

        (Address, Locality) = (address, locality);
        Raise(new BranchMoved(Id, address.FoundBy, now));
        return Result.Success;
    }

    /// <summary>The only way from hidden to public. It says nothing when it is public already.</summary>
    public Result PublishAddress(DateTimeOffset now)
    {
        if (Life.State is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (IsAddressPublic)
            return Result.Success;

        IsAddressPublic = true;
        Raise(new AddressPublished(Id, now));
        return Result.Success;
    }

    /// <summary>In any moment of its life: it may be somebody's home.</summary>
    public void HideAddress(DateTimeOffset now)
    {
        if (!IsAddressPublic)
            return;

        IsAddressPublic = false;
        Raise(new AddressHidden(Id, now));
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
