using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles.Events;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Profiles;

/// <summary>
/// What a branch tells of itself, and how the public reaches it. It has the id of its branch and a version of its own,
/// so whoever writes the description, or the machine that translates it, never stops whoever changes what the branch is.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class BranchProfile : AggregateRoot<BranchId>
{
    private readonly List<BranchTag> _chosenTags = [];

    private BranchProfile(BranchId id, Locale language)
        : base(id) => Language = language;

    /// <summary>The one it writes in, born as the one of its business.</summary>
    public Locale Language { get; private set; }

    /// <summary>What it tells of itself, with its translations. None when it tells what its business does.</summary>
    public TranslatedText? Description { get; private set; }

    /// <summary>What it says it has, in no order: each one knows its place.</summary>
    public IReadOnlyList<BranchTag> ChosenTags => _chosenTags;

    /// <summary>The same in its order. What is not here was not said, and is not told as missing.</summary>
    public IReadOnlyList<TagCode> Tags => [.. _chosenTags.OrderBy(tag => tag.Position).Select(tag => tag.Code)];

    /// <summary>Its own ones. What it does not say is the one of its business.</summary>
    public PhoneNumber? Phone { get; private set; }

    public PhoneNumber? Whatsapp { get; private set; }

    public ContactEmail? Email { get; private set; }

    public Website? Website { get; private set; }

    public InstagramUser? Instagram { get; private set; }

    public FacebookUser? Facebook { get; private set; }

    public TikTokUser? Tiktok { get; private set; }

    public XUser? X { get; private set; }

    /// <summary>Whether somebody can call or write to it, and not only to its business.</summary>
    public bool IsReached => this is not { Phone: null, Whatsapp: null, Email: null };

    /// <summary>What other modules hear of it.</summary>
    public BranchProfileFacts Facts => new(Language, [.. Tags]);

    /// <summary>The one of a new branch.</summary>
    /// <param name="branch">The branch.</param>
    /// <param name="language">The language of its business.</param>
    /// <param name="tags">The ones of the branch it is copied from, if any.</param>
    public static BranchProfile Of(BranchId branch, Locale language, IEnumerable<TagCode> tags)
    {
        BranchProfile profile = new(branch, language);
        profile.Choose(tags);
        return profile;
    }

    /// <summary>
    /// Changes what is said and leaves the rest. Saying the same again changes nothing, and nobody hears of it.
    /// </summary>
    /// <param name="changes">What is said.</param>
    /// <param name="life">The one of its branch.</param>
    /// <param name="today">The day of work it is there.</param>
    /// <param name="now">The instant.</param>
    public Result Edit(BranchProfileChanges changes, BranchLife life, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(life);
        if (life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        var isChanged = false;
        Language = Take(Language, changes.Language ?? Language);
        Description = Take(
            Description,
            changes.Description.IsMade ? changes.Description.Value?.In(Language).Keeping(Description) : Description
        );
        Phone = Take(Phone, changes.Contact.Phone.Over(Phone));
        Whatsapp = Take(Whatsapp, changes.Contact.Whatsapp.Over(Whatsapp));
        Email = Take(Email, changes.Contact.Email.Over(Email));
        Website = Take(Website, changes.Contact.Website.Over(Website));
        Instagram = Take(Instagram, changes.Contact.Instagram.Over(Instagram));
        Facebook = Take(Facebook, changes.Contact.Facebook.Over(Facebook));
        Tiktok = Take(Tiktok, changes.Contact.Tiktok.Over(Tiktok));
        X = Take(X, changes.Contact.X.Over(X));
        if (changes.Tags is { } tags)
            isChanged |= Choose(tags);

        if (isChanged)
            Tell(life, now);

        return Result.Success;

        T Take<T>(T before, T after)
        {
            isChanged |= !EqualityComparer<T>.Default.Equals(before, after);
            return after;
        }
    }

    /// <summary>Writes its description in another language. No machine replaces it.</summary>
    public Result WriteTranslation(
        Locale language,
        TranslatableText translation,
        BranchLife life,
        DateOnly today,
        DateTimeOffset now
    ) => Translate(written => written.TranslateByHand(language, translation), life, today, now);

    /// <summary>Forgets a translation, so a machine writes that language again.</summary>
    public Result DeleteTranslation(Locale language, BranchLife life, DateOnly today, DateTimeOffset now) =>
        Translate(written => written.Without(language), life, today, now);

    /// <summary>Chooses the languages its description is not translated to, in place of the ones before.</summary>
    public Result TurnOff(IReadOnlyCollection<Locale> languages, BranchLife life, DateOnly today, DateTimeOffset now) =>
        Translate(written => written.TurningOff(languages), life, today, now);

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

    /// <summary>
    /// Its branch begins to work: other modules hear what it tells of itself, with what they hear of the branch.
    /// </summary>
    public void Launch(DateTimeOffset now) => Raise(new BranchProfileChanged(Id, now, Facts));

    /// <summary>In the order they are said, each one once. The ones that stay in their place are not written again.</summary>
    /// <returns>Whether anything changed.</returns>
    private bool Choose(IEnumerable<TagCode> tags)
    {
        List<BranchTag> chosen = [.. tags.Distinct().Select((code, position) => new BranchTag(code, position))];
        var gone = _chosenTags.RemoveAll(tag => !chosen.Contains(tag));
        List<BranchTag> added = [.. chosen.Except(_chosenTags)];
        _chosenTags.AddRange(added);
        return gone + added.Count > 0;
    }

    private Result Translate(
        Func<TranslatedText, Result<TranslatedText>> change,
        BranchLife life,
        DateOnly today,
        DateTimeOffset now
    )
    {
        if (life.StateOn(today) is BranchState.ClosedForGood)
            return BranchErrors.ClosedForGood;

        if (Description is null)
            return BranchErrors.NoDescription;

        var after = change(Description);
        if (after.IsFailure)
            return after.Error;

        if (after.Value == Description)
            return Result.Success;

        Description = after.Value;
        Tell(life, now);
        return Result.Success;
    }

    /// <summary>Other modules hear of it from the day its branch works on, and never of one in preparation.</summary>
    private void Tell(BranchLife life, DateTimeOffset now)
    {
        if (life.State is not BranchState.InPreparation)
            Raise(new BranchProfileChanged(Id, now, Facts));
    }
}
