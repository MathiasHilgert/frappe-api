using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles.Events;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// What a business says of itself: its name, what it is, its texts and how to reach it. It belongs to the business and
/// has its id; who owns it and whether it is open are of <see cref="Business"/>, which changes apart.
/// </summary>
[AuditReadBy(BusinessPermissions.View)]
internal sealed class Profile : AggregateRoot<BusinessId>
{
    private readonly List<BusinessTypeCode> _otherTypes = [];

    private Profile(BusinessId id, BusinessName name, BusinessTypeCode mainType, Locale language)
        : base(id)
    {
        Name = name;
        MainType = mainType;
        Language = language;
    }

    public BusinessName Name { get; private set; }

    public BusinessTypeCode MainType { get; private set; }

    public IReadOnlyList<BusinessTypeCode> OtherTypes => _otherTypes;

    /// <summary>The language the business writes in, and is spoken to in when nobody asks for another.</summary>
    public Locale Language { get; private set; }

    public TranslatedText? Phrase { get; private set; }

    public TranslatedText? Description { get; private set; }

    public PhoneNumber? Phone { get; private set; }

    public PhoneNumber? Whatsapp { get; private set; }

    public ContactEmail? Email { get; private set; }

    public Website? Website { get; private set; }

    public InstagramUser? Instagram { get; private set; }

    public FacebookUser? Facebook { get; private set; }

    public TikTokUser? Tiktok { get; private set; }

    public XUser? X { get; private set; }

    /// <summary>The logo that is seen.</summary>
    public PictureId? Logo { get; private set; }

    public Uri? LogoLargeUrl { get; private set; }

    public Uri? LogoSmallUrl { get; private set; }

    /// <summary>
    /// The logo that was chosen and is not seen yet, or never will when <see cref="LogoRefusal"/> says so. The one before is
    /// seen meanwhile.
    /// </summary>
    public PictureId? NextLogo { get; private set; }

    public LogoRefusal? LogoRefusal { get; private set; }

    /// <summary>Which choice of a logo it is. An answer about an older one is of no use.</summary>
    [NotAudited("It tells a choice from the next one. The logo that was chosen is audited.")]
    public LogoRevision LogoRevision { get; private set; }

    public static Profile Of(BusinessId id, ProfileDraft draft)
    {
        var profile = new Profile(id, draft.Name, draft.Types.Main, draft.Language)
        {
            Phrase = draft.Phrase?.In(draft.Language),
            Description = draft.Description?.In(draft.Language),
            Phone = draft.Contact.Phone,
            Whatsapp = draft.Contact.Whatsapp,
            Email = draft.Contact.Email,
            Website = draft.Contact.Website,
            Instagram = draft.Contact.Instagram,
            Facebook = draft.Contact.Facebook,
            Tiktok = draft.Contact.Tiktok,
            X = draft.Contact.X,
        };
        profile._otherTypes.AddRange(draft.Types.Others);
        return profile;
    }

    /// <summary>
    /// Changes what is said and leaves the rest. Saying the same again changes nothing: nobody hears of it, and no
    /// translation is lost.
    /// </summary>
    public Result Edit(ProfileChanges changes, DateTimeOffset now)
    {
        var types = TypesChosen.Create(changes.MainType ?? MainType, changes.OtherTypes ?? _otherTypes);
        if (types.IsFailure)
            return ProfileErrors.Types(types.Error);

        var isChanged = Choose(types.Value);
        Name = Take(Name, changes.Name ?? Name);
        Language = Take(Language, changes.Language ?? Language);
        Phrase = Take(Phrase, changes.Phrase.IsMade ? changes.Phrase.Value?.In(Language).Keeping(Phrase) : Phrase);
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

        if (isChanged)
            Raise(new ProfileChanged(Id, now));

        if (changes.Logo.IsMade)
            Choose(changes.Logo.Value, now);

        return Result.Success;

        T Take<T>(T before, T after)
        {
            isChanged |= !EqualityComparer<T>.Default.Equals(before, after);
            return after;
        }
    }

    /// <summary>
    /// The logo that was chosen is ready. Says whether it is the one that is seen now: one that nobody waits for any more is
    /// left alone.
    /// </summary>
    public bool Show(ReadyLogo logo, LogoRevision revision)
    {
        if (!IsWaitingFor(logo.Picture, revision))
            return false;

        Logo = logo.Picture;
        LogoLargeUrl = logo.LargeUrl;
        LogoSmallUrl = logo.SmallUrl;
        NextLogo = null;
        return true;
    }

    /// <summary>The logo that was chosen will not be seen, and whoever chose it can read why. The one before stays.</summary>
    public void Refuse(PictureId picture, LogoRevision revision, LogoRefusal reason)
    {
        if (IsWaitingFor(picture, revision))
            LogoRefusal = reason;
    }

    /// <summary>The text as it is written, with its translations; none when the business has not written it.</summary>
    public TranslatedText? Written(ProfileText text) => text is ProfileText.Phrase ? Phrase : Description;

    /// <summary>Writes a text in another language. No machine replaces it.</summary>
    public Result WriteTranslation(
        ProfileText text,
        Locale language,
        TranslatableText translation,
        DateTimeOffset now
    ) => Change(text, written => written.TranslateByHand(language, translation), now);

    /// <summary>Forgets a translation, so a machine writes that language again.</summary>
    public Result DeleteTranslation(ProfileText text, Locale language, DateTimeOffset now) =>
        Change(text, written => written.Without(language), now);

    /// <summary>Chooses the languages a text is not translated to, in place of the ones before.</summary>
    public Result TurnOff(ProfileText text, IReadOnlyCollection<Locale> languages, DateTimeOffset now) =>
        Change(text, written => written.TurningOff(languages), now);

    /// <summary>Keeps what a machine made on its own. What no longer applies is left out, and nobody is told.</summary>
    public Result KeepTranslations(ProfileText text, IReadOnlyList<MachineTranslation> translations)
    {
        if (Written(text) is not { } written)
            return ProfileErrors.NoText;

        Put(text, translations.Aggregate(written, (kept, made) => kept.Accept(made.Language, made.Text, made.Of)));
        return Result.Success;
    }

    private bool Choose(TypesChosen types)
    {
        if (types.Main == MainType && types.Others.SequenceEqual(_otherTypes))
            return false;

        MainType = types.Main;
        _otherTypes.Clear();
        _otherTypes.AddRange(types.Others);
        return true;
    }

    /// <summary>One that was refused may be chosen again: some were for a reason that is over.</summary>
    private void Choose(PictureId? picture, DateTimeOffset now)
    {
        if (picture == (NextLogo ?? Logo) && LogoRefusal is null)
            return;

        LogoRevision = LogoRevision.Next();
        LogoRefusal = null;
        // Whoever goes back to the one that is seen only leaves the other: it was never left, so there is nothing to wait for.
        NextLogo = picture == Logo ? null : picture;
        if (picture is null)
            (Logo, LogoLargeUrl, LogoSmallUrl) = (null, null, null);

        Raise(new LogoChanged(Id, picture, now));
    }

    private bool IsWaitingFor(PictureId picture, LogoRevision revision) =>
        NextLogo == picture && LogoRevision == revision && LogoRefusal is null;

    private Result Change(ProfileText text, Func<TranslatedText, Result<TranslatedText>> change, DateTimeOffset now)
    {
        if (Written(text) is not { } before)
            return ProfileErrors.NoText;

        var after = change(before);
        if (after.IsFailure)
            return after.Error;

        if (after.Value == before)
            return Result.Success;

        Put(text, after.Value);
        Raise(new ProfileChanged(Id, now));
        return Result.Success;
    }

    private void Put(ProfileText text, TranslatedText written)
    {
        if (text is ProfileText.Phrase)
            Phrase = written;
        else
            Description = written;
    }
}
