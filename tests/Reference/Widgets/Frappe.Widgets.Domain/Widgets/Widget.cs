using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets.Events;

namespace Frappe.Widgets.Domain.Widgets;

[AuditReadBy("widgets.widget.view")]
internal sealed class Widget : AggregateRoot<WidgetId>
{
    private readonly List<WidgetPart> _parts = [];

    private Widget(WidgetId id, WidgetName name)
        : base(id)
    {
        Name = name;
        Status = WidgetStatus.Active;
    }

    public WidgetName Name { get; private set; }

    public WidgetStatus Status { get; private set; }

    public WidgetCalibration Calibration { get; private set; }

    public ContactEmail? Contact { get; private set; }

    /// <summary>The photo that is seen.</summary>
    public PhotoId? Photo { get; private set; }

    public Uri? PhotoLargeUrl { get; private set; }

    public Uri? PhotoSmallUrl { get; private set; }

    /// <summary>The photo that was chosen and is being prepared. Until it is ready, the one before is seen.</summary>
    public PhotoId? NextPhoto { get; private set; }

    /// <summary>Which choice of a photo it is. An answer about an older one is of no use.</summary>
    public PhotoRevision PhotoRevision { get; private set; }

    /// <summary>What the widget is for, in the language somebody wrote it in and in those it was translated to.</summary>
    public TranslatedText? Description { get; private set; }

    public IReadOnlyList<WidgetPart> Parts => _parts;

    public static Result<Widget> Assemble(WidgetName name, IReadOnlyList<WidgetPartDraft> parts, DateTimeOffset now)
    {
        if (parts.Count == 0)
            return WidgetErrors.NoParts;

        var widget = new Widget(WidgetId.New(), name);
        widget._parts.AddRange(parts.Select(WidgetPart.From));
        widget.Raise(new WidgetAssembled(widget.Id, name, parts, now));
        return widget;
    }

    public Result ChangePartQuantity(WidgetPartId partId, Quantity quantity)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        var part = _parts.Find(candidate => candidate.Id == partId);
        if (part is null)
            return WidgetErrors.PartNotFound(partId);

        part.ChangeQuantity(quantity);
        return Result.Success;
    }

    public Result AssignContact(ContactEmail contact)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        Contact = contact;
        return Result.Success;
    }

    public Result ChoosePhoto(PhotoId photo)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        if (photo == (NextPhoto ?? Photo))
            return Result.Success;

        // Whoever goes back to the one that is seen only leaves the other: it was never left, so there is nothing to wait for.
        PhotoRevision = PhotoRevision.Next();
        NextPhoto = photo == Photo ? null : photo;
        return Result.Success;
    }

    /// <summary>The photo that was chosen is ready. One that nobody waits for any more is left alone.</summary>
    public void ShowPhoto(WidgetPhoto photo, PhotoRevision revision)
    {
        if (!IsWaitingFor(photo.Id, revision))
            return;

        Photo = photo.Id;
        PhotoLargeUrl = photo.LargeUrl;
        PhotoSmallUrl = photo.SmallUrl;
        NextPhoto = null;
    }

    /// <summary>The photo that was chosen will not be seen: the one before stays.</summary>
    public void RefusePhoto(PhotoId photo, PhotoRevision revision)
    {
        if (IsWaitingFor(photo, revision))
            NextPhoto = null;
    }

    /// <summary>Says what it is for. The translations that still stand are kept.</summary>
    public Result Describe(TranslatedText description)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        Description = description.Keeping(Description);
        return Result.Success;
    }

    public Result WriteTranslation(Locale language, TranslatableText text)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        if (Description is null)
            return WidgetErrors.NoDescription(Id);

        var translated = Description.TranslateByHand(language, text);
        if (translated.IsFailure)
            return translated.Error;

        Description = translated.Value;
        return Result.Success;
    }

    /// <summary>The description, when a machine may translate it.</summary>
    public Result<TranslatedText> DescriptionToTranslate()
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        if (Description is null)
            return WidgetErrors.NoDescription(Id);

        return Description.Mode == TranslationMode.Original ? WidgetErrors.DescriptionIsOriginal(Id) : Description;
    }

    /// <summary>
    /// Takes what a machine made of it because a person asked. It may have changed since: what no longer applies is
    /// left out.
    /// </summary>
    public Result<TranslatedText> AcceptTranslations(IReadOnlyList<MachineTranslation> translations)
    {
        var current = DescriptionToTranslate();
        if (current.IsFailure)
            return current;

        var description = translations.Aggregate(current.Value, (text, one) =>
            text.AcceptAsked(one.Language, one.Text, one.Of)
        );
        Description = description;
        return description;
    }

    /// <summary>
    /// Takes what a machine made of it on its own. The answer took a while: what no longer applies is left out.
    /// </summary>
    public Result KeepTranslations(IReadOnlyList<MachineTranslation> translations)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        Description = translations.Aggregate(Description, (text, one) => text?.Accept(one.Language, one.Text, one.Of));
        return Result.Success;
    }

    public Result DeleteTranslation(Locale language)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        Description = Description?.Without(language);
        return Result.Success;
    }

    /// <summary>Mints the attempt's id here, so that everything that follows names this attempt and no other.</summary>
    public Result<CalibrationId> RequestCalibration(DateTimeOffset now)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        if (Calibration == WidgetCalibration.Running)
            return WidgetErrors.CalibrationRunning(Id);

        var attempt = CalibrationId.New();
        Calibration = WidgetCalibration.Running;
        Raise(new WidgetCalibrationRequested(Id, attempt, now));
        return attempt;
    }

    public Result CompleteCalibration()
    {
        var ended = EndCalibration(WidgetCalibration.Calibrated);
        if (ended.IsSuccess)
            Raise(new WidgetCalibrated(Id));

        return ended;
    }

    /// <summary>The attempt came to nothing: the widget may be calibrated again.</summary>
    public Result AbandonCalibration() => EndCalibration(WidgetCalibration.None);

    public Result Archive(DateTimeOffset now)
    {
        if (Status != WidgetStatus.Active)
            return WidgetErrors.NotActive(Id);

        Status = WidgetStatus.Archived;
        Raise(new WidgetArchived(Id, now));
        return Result.Success;
    }

    private Result EndCalibration(WidgetCalibration ended)
    {
        if (Calibration != WidgetCalibration.Running)
            return WidgetErrors.CalibrationNotRunning(Id);

        Calibration = ended;
        return Result.Success;
    }

    private bool IsWaitingFor(PhotoId photo, PhotoRevision revision) => NextPhoto == photo && PhotoRevision == revision;
}
