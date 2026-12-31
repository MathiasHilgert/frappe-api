using Frappe.Branches.Domain.Branches.Events;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

/// <summary>
/// A place where a business serves: what it is, where, and how it lives. It is of one business from its birth to its
/// end. Everything about its time is in its schedule.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class Branch : AggregateRoot<BranchId>
{
    /// <summary>How far ahead a last day may be. Nothing is loaded further.</summary>
    public const int MonthsAhead = 24;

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

    /// <summary>What it tells of itself, with its translations. None when it tells what its business does.</summary>
    public TranslatedText? Description { get; private set; }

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

    /// <summary>
    /// The first time it was put in service. It is never taken back: it says that the branch has a history.
    /// </summary>
    public DateTimeOffset? FirstLaunchedAt { get; private set; }

    public DateOnly? LastDay { get; private set; }

    public ClosingReasonCode? ClosingReason { get; private set; }

    public DateTimeOffset? ClosedForGoodAt { get; private set; }

    /// <summary>
    /// When somebody last decided whether it closes, and when. Nothing decided since tells that a mail about it is
    /// still true, and the same day may be chosen twice.
    /// </summary>
    [NotAudited("The last day and the closure are, and their entry says when.")]
    public DateTimeOffset? ClosingDecidedAt { get; private set; }

    public BranchLife Life => new(LaunchedAt, LastDay, ClosedForGoodAt);

    /// <summary>What other modules hear of it.</summary>
    public BranchFacts Facts =>
        new(
            Life.State,
            LastDay,
            Name,
            Type,
            [.. Offers],
            Country,
            Locality,
            Neighbourhood,
            IsAddressPublic,
            Currency,
            Language,
            [.. Tags]
        );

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
        branch._tags.AddRange(draft.Tags.Distinct());
        branch.Raise(new BranchCreated(id, now));
        return branch;
    }

    /// <summary>
    /// Changes what is said and leaves the rest. Saying the same again changes nothing, and nobody hears of it.
    /// </summary>
    public Result Edit(BranchChanges changes, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.TouchTheAddress && Address is null)
            return BranchErrors.NoAddress;

        if (Life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (Life.State is BranchState.InService && changes.Offers is { Count: 0 })
            return BranchErrors.RequiredInService;

        var corrected = changes.Point is null ? null : Address!.Correcting(changes.Point);
        if (corrected is { IsFailure: true })
            return corrected.Error;

        var isChanged = false;
        Name = Take(Name, changes.Name ?? Name);
        FoldedName = Name.Folded;
        Type = Take(Type, changes.Type ?? Type);
        Currency = Take(Currency, changes.Currency ?? Currency);
        Language = Take(Language, changes.Language ?? Language);
        Description = Take(
            Description,
            changes.Description.IsMade ? changes.Description.Value?.In(Language).Keeping(Description) : Description
        );
        Neighbourhood = Take(Neighbourhood, changes.Neighbourhood.Over(Neighbourhood));
        Address = Take(Address, (corrected?.Value ?? Address)?.With(changes.Unit, changes.Floor, changes.InsideOf));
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
            Tell(now);

        return Result.Success;

        T Take<T>(T before, T after)
        {
            isChanged |= !EqualityComparer<T>.Default.Equals(before, after);
            return after;
        }
    }

    /// <summary>Writes its description in another language. No machine replaces it.</summary>
    public Result WriteTranslation(Locale language, TranslatableText translation, DateOnly today, DateTimeOffset now) =>
        Translate(written => written.TranslateByHand(language, translation), today, now);

    /// <summary>Forgets a translation, so a machine writes that language again.</summary>
    public Result DeleteTranslation(Locale language, DateOnly today, DateTimeOffset now) =>
        Translate(written => written.Without(language), today, now);

    /// <summary>Chooses the languages its description is not translated to, in place of the ones before.</summary>
    public Result TurnOff(IReadOnlyCollection<Locale> languages, DateOnly today, DateTimeOffset now) =>
        Translate(written => written.TurningOff(languages), today, now);

    /// <summary>Keeps what a machine made on its own. What no longer applies is left out, and nobody is told.</summary>
    public Result KeepTranslations(IReadOnlyList<MachineTranslation> translations)
    {
        if (Description is null)
            return BranchErrors.NoDescription;

        Description = translations.Aggregate(Description, (kept, made) =>
            kept.Accept(made.Language, made.Text, made.Of)
        );
        return Result.Success;
    }

    /// <summary>Whether it is in preparation, which is when its address is said and corrected.</summary>
    public Result MayBePut(DateOnly today) =>
        Life.StateOn(today) switch
        {
            BranchState.InPreparation => Result.Success,
            BranchState.ClosedForGood => BranchErrors.ClosedForGood,
            _ => BranchErrors.InService,
        };

    /// <summary>Whether it works, so another address is a move.</summary>
    public Result MayMove(DateOnly today) => WorksOn(today);

    /// <summary>Puts one in preparation somewhere. Whether others see it does not change.</summary>
    public Result SetAddress(Address address, LocalityCode locality, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(address);
        var may = MayBePut(today);
        if (may.IsFailure)
            return may;

        if (IsAt(address, locality))
        {
            Address = Address!.Keeping(address);
            return Result.Success;
        }

        PutAt(address, locality);
        Raise(new AddressSet(Id, address.FoundBy, now));
        return Result.Success;
    }

    /// <summary>
    /// Takes one that works to another place. It is the same branch, with its history and its hours, and one that hid
    /// where it was goes on hiding it. The same address with its point corrected is no move.
    /// </summary>
    public Result Relocate(Address address, LocalityCode locality, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(address);
        var may = MayMove(today);
        if (may.IsFailure)
            return may;

        if (IsAt(address, locality))
        {
            if (Address!.Point != address.Point)
            {
                Address = Address.Keeping(address);
                Tell(now);
            }

            return Result.Success;
        }

        PutAt(address, locality);
        Raise(new BranchMoved(Id, address.FoundBy, now));
        Tell(now);
        return Result.Success;
    }

    /// <summary>Whether it is there already, though its point on the map is a little off.</summary>
    public bool IsAt(Address address, LocalityCode locality) =>
        Locality == locality && Address?.Keeping(address) is not null;

    /// <summary>It becomes a food truck, which has no address: each of its stops says its place.</summary>
    public Result BecomeFoodTruck(BranchTypeCode type, DateOnly today, DateTimeOffset now)
    {
        if (Life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        (Type, Address) = (type, null);
        Raise(new BranchConverted(Id, IsFoodTruck: true, now));
        Tell(now);
        return Result.Success;
    }

    /// <summary>
    /// It stops being a food truck, and is somewhere. Nobody else sees where until its owner publishes it: they never
    /// said that others may.
    /// </summary>
    public Result SettleAt(
        BranchTypeCode type,
        Address address,
        LocalityCode locality,
        DateOnly today,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(address);
        if (Life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        PutAt(address, locality);
        (Type, IsAddressPublic) = (type, false);
        Raise(new AddressSet(Id, address.FoundBy, now));
        Raise(new BranchConverted(Id, IsFoodTruck: false, now));
        Tell(now);
        return Result.Success;
    }

    /// <summary>The only way from hidden to public. It says nothing when it is public already.</summary>
    public Result PublishAddress(DateOnly today, DateTimeOffset now)
    {
        if (Life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (IsAddressPublic)
            return Result.Success;

        IsAddressPublic = true;
        Raise(new AddressPublished(Id, now));
        Tell(now);
        return Result.Success;
    }

    /// <summary>In any moment of its life: it may be somebody's home.</summary>
    public void HideAddress(DateTimeOffset now)
    {
        if (!IsAddressPublic)
            return;

        IsAddressPublic = false;
        Raise(new AddressHidden(Id, now));
        Tell(now);
    }

    /// <summary>Puts it in service, once it lacks nothing. It says all that is lacking at once.</summary>
    public Result Launch(Readiness readiness, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(readiness);
        var may = MayBeLaunched(today);
        if (may.IsFailure)
            return may;

        if (readiness.Missing is { Count: > 0 } missing)
            return BranchErrors.NotReady(missing);

        LaunchedAt = now;
        FirstLaunchedAt ??= now;
        Raise(new BranchLaunched(Id, now, Facts));
        return Result.Success;
    }

    /// <summary>
    /// Closes it for good, now. One that worked once and is in preparation again may be closed too, since it is never
    /// deleted.
    /// </summary>
    public Result Close(ClosingReasonCode reason, DateOnly today, DateTimeOffset now)
    {
        if (Life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (FirstLaunchedAt is null)
            return BranchErrors.NotInService;

        // A last day that was going to come does not come any more.
        (ClosedForGoodAt, ClosingReason, LastDay, ClosingDecidedAt) = (now, reason, null, now);

        // Of one that did not start again nobody heard since it was closed the last time.
        if (LaunchedAt is not null)
            Raise(new BranchClosed(Id, now, Facts));

        return Result.Success;
    }

    /// <summary>
    /// Writes down that its last day ended, which makes it closed for good since then. It says whether there was
    /// anything to write.
    /// </summary>
    /// <param name="today">The day of work it is.</param>
    /// <param name="endedAt">When its last day ended.</param>
    public bool Settle(DateOnly today, DateTimeOffset endedAt)
    {
        if (Life.State is not BranchState.InService || Life.StateOn(today) is not BranchState.ClosedForGood)
            return false;

        ClosedForGoodAt = endedAt;
        Raise(new BranchClosed(Id, endedAt, Facts));
        return true;
    }

    /// <summary>Says the last day of work it serves, whole. After it, it is closed for good.</summary>
    /// <param name="day">The day.</param>
    /// <param name="reason">Why it closes.</param>
    /// <param name="today">The day of work it is.</param>
    /// <param name="now">The instant.</param>
    public Result SetLastDay(DateOnly day, ClosingReasonCode reason, DateOnly today, DateTimeOffset now)
    {
        var works = WorksOn(today);
        if (works.IsFailure)
            return works;

        if (day < today)
            return BranchErrors.LastDayPassed;

        if (day > today.AddMonths(MonthsAhead))
            return BranchErrors.LastDayTooFar;

        if (LastDay == day && ClosingReason == reason)
            return Result.Success;

        var isAnother = LastDay != day;
        (LastDay, ClosingReason) = (day, reason);

        // The reason is for its owner, and leaves with nobody.
        if (isAnother)
        {
            ClosingDecidedAt = now;
            Raise(new BranchLastDayChanged(Id, now, Facts));
        }

        return Result.Success;
    }

    /// <summary>It goes on. Once its last day ended, that is not taken back: it is opened again.</summary>
    public Result TakeBackLastDay(DateOnly today, DateTimeOffset now)
    {
        var works = WorksOn(today);
        if (works.IsFailure)
            return works;

        if (LastDay is null)
            return Result.Success;

        (LastDay, ClosingReason, ClosingDecidedAt) = (null, null, now);
        Raise(new BranchLastDayChanged(Id, now, Facts));
        return Result.Success;
    }

    /// <summary>
    /// Takes one that is closed for good back to preparation, with everything it had. Another branch may have its name
    /// by now, so it may come back with another one.
    /// </summary>
    public Result Reopen(BranchName? name, DateTimeOffset now)
    {
        if (Life.State is not BranchState.ClosedForGood)
            return BranchErrors.NotClosed;

        (LaunchedAt, LastDay, ClosingReason, ClosedForGoodAt, ClosingDecidedAt) = (null, null, null, null, null);
        if (name is not null)
            (Name, FoldedName) = (name, name.Folded);

        Raise(new BranchReopened(Id, now));
        return Result.Success;
    }

    /// <summary>Whether it is in preparation, which is the only thing that is put in service.</summary>
    public Result MayBeLaunched(DateOnly today) =>
        Life.StateOn(today) switch
        {
            BranchState.InPreparation => Result.Success,
            BranchState.ClosedForGood => BranchErrors.ClosedForGood,
            _ => BranchErrors.InService,
        };

    /// <summary>Only one that never worked goes away: nothing is lost with it.</summary>
    public Result Delete(DateTimeOffset now)
    {
        if (FirstLaunchedAt is not null)
            return BranchErrors.WasInService;

        Raise(new BranchDeleted(Id, now));
        return Result.Success;
    }

    /// <summary>
    /// Puts these in place of the ones there are; none to leave them. It says whether anything changed.
    /// </summary>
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

    private Result Translate(Func<TranslatedText, Result<TranslatedText>> change, DateOnly today, DateTimeOffset now)
    {
        if (Life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (Description is null)
            return BranchErrors.NoDescription;

        var after = change(Description);
        if (after.IsFailure)
            return after.Error;

        if (after.Value == Description)
            return Result.Success;

        Description = after.Value;
        Tell(now);
        return Result.Success;
    }

    /// <summary>Its owner wrote the neighbourhood, and it is of the city it was in.</summary>
    private void PutAt(Address address, LocalityCode locality)
    {
        if (Locality != locality)
            Neighbourhood = null;

        (Address, Locality) = (address, locality);
    }

    private Result WorksOn(DateOnly today) =>
        Life.StateOn(today) switch
        {
            BranchState.InService => Result.Success,
            BranchState.ClosedForGood => BranchErrors.ClosedForGood,
            _ => BranchErrors.NotInService,
        };

    /// <summary>Other modules hear of it from the day it works on, and never of one in preparation.</summary>
    private void Tell(DateTimeOffset now)
    {
        if (Life.State is not BranchState.InPreparation)
            Raise(new BranchChanged(Id, now, Facts));
    }
}
