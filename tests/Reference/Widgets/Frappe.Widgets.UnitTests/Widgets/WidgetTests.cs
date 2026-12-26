using Frappe.Platform.Domain;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Widgets;

public sealed class WidgetTests
{
    private static readonly DateTimeOffset Now = WidgetBuilder.Now;

    private static readonly ContactEmail Contact = ContactEmail.Create("ada@example.com").Value;

    private static readonly Locale Spanish = Locale.Create("es").Value;

    private static readonly TranslatedText Description = Describing("Turns a chain");

    [Test]
    public async Task Assemble_WithParts_RaisesWidgetAssembled()
    {
        var name = WidgetBuilder.Name("Sprocket");
        WidgetPartDraft[] parts = [WidgetBuilder.Part("Bolt", 4), WidgetBuilder.Part("Nut", 8)];

        var result = Widget.Assemble(name, parts, Now);

        var widget = result.Value;
        await Assert.That(widget.Status).IsEqualTo(WidgetStatus.Active);
        await Assert
            .That(widget.Parts.Select(part => part.Name.Value))
            .IsEquivalentTo(["Bolt", "Nut"], CollectionOrdering.Matching);
        await Assert.That(widget.DomainEvents.Single()).IsEqualTo(new WidgetAssembled(widget.Id, name, parts, Now));
    }

    [Test]
    public async Task Assemble_WithoutParts_ReturnsNoParts()
    {
        var result = Widget.Assemble(WidgetBuilder.Name("Sprocket"), [], Now);

        await Assert.That(result.Error).IsEqualTo(WidgetErrors.NoParts);
    }

    [Test]
    public async Task Archive_WhenActive_RaisesWidgetArchived()
    {
        var widget = new WidgetBuilder().Build();

        var result = widget.Archive(Now);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(widget.Status).IsEqualTo(WidgetStatus.Archived);
        await Assert.That(widget.DomainEvents.Single()).IsEqualTo(new WidgetArchived(widget.Id, Now));
    }

    [Test]
    public async Task Archive_WhenAlreadyArchived_ReturnsNotActive()
    {
        var widget = new WidgetBuilder().Archived().Build();

        var result = widget.Archive(Now);

        await Assert.That(result.Error.Code).IsEqualTo(WidgetErrors.NotActiveCode);
        await Assert.That(widget.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task ChangePartQuantity_OfExistingPart_ChangesOnlyThatPart()
    {
        var widget = new WidgetBuilder().WithParts(2).Build();
        var part = widget.Parts[1];

        var result = widget.ChangePartQuantity(part.Id, Quantity.Create(9).Value);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert
            .That(widget.Parts.Select(candidate => candidate.Quantity.Value))
            .IsEquivalentTo([4, 9], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ChangePartQuantity_OfUnknownPart_ReturnsPartNotFound()
    {
        var widget = new WidgetBuilder().Build();

        var result = widget.ChangePartQuantity(WidgetPartId.New(), Quantity.Create(9).Value);

        await Assert.That(result.Error.Code).IsEqualTo(WidgetErrors.PartNotFoundCode);
    }

    [Test]
    [Arguments(1, nameof(WidgetSize.Simple))]
    [Arguments(2, nameof(WidgetSize.Compound))]
    public async Task WidgetAssembled_CountsAWidgetOfSeveralPartsAsCompound(int parts, string size)
    {
        WidgetPartDraft[] drafts = [.. Enumerable.Repeat(WidgetBuilder.Part(), parts)];

        var assembled = new WidgetAssembled(WidgetId.New(), WidgetBuilder.Name("Sprocket"), drafts, Now);

        await Assert.That(assembled.Size.ToString()).IsEqualTo(size);
    }

    [Test]
    public async Task AnArchivedWidget_RefusesEveryChange()
    {
        var widget = new WidgetBuilder().Archived().Build();

        Error[] errors =
        [
            widget.ChangePartQuantity(widget.Parts[0].Id, Quantity.Create(9).Value).Error,
            widget.AssignContact(Contact).Error,
            widget.AttachPhoto(PhotoId.New()).Error,
            widget.Describe(Description).Error,
            widget.WriteTranslation(Spanish, Text("Mueve una cadena")).Error,
            widget.DeleteTranslation(Spanish).Error,
            widget.DescriptionToTranslate().Error,
            widget.AcceptTranslations([]).Error,
            widget.RequestCalibration(Now).Error,
        ];

        await Assert.That(errors.Select(error => error.Code)).ContainsOnly(code => code is WidgetErrors.NotActiveCode);
        await Assert.That(widget.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task AnActiveWidget_KeepsWhatItIsGiven()
    {
        var widget = new WidgetBuilder().Build();
        var photo = PhotoId.New();

        Result[] results = [widget.AssignContact(Contact), widget.AttachPhoto(photo), widget.Describe(Description)];

        await Assert.That(results.All(result => result.IsSuccess)).IsTrue();
        await Assert.That(widget.Contact).IsEqualTo(Contact);
        await Assert.That(widget.Photo).IsEqualTo(photo);
        await Assert.That(widget.Description).IsEqualTo(Description);
    }

    [Test]
    public async Task Describe_Again_KeepsWhatAPersonTranslated()
    {
        var widget = Translated();

        var described = widget.Describe(Describing("Turns two chains"));

        await Assert.That(described.IsSuccess).IsTrue();
        await Assert.That(widget.Description!.Original.Value).IsEqualTo("Turns two chains");
        await Assert.That(widget.Description.For(Spanish)).IsEqualTo("Mueve una cadena");
        await Assert.That(widget.Description.IsOutdated(Spanish)).IsTrue();
    }

    [Test]
    public async Task WriteTranslation_OfAWidgetNobodyDescribed_ReturnsNoDescription()
    {
        var result = new WidgetBuilder().Build().WriteTranslation(Spanish, Text("Mueve una cadena"));

        await Assert.That(result.Error.Code).IsEqualTo(WidgetErrors.NoDescriptionCode);
    }

    [Test]
    public async Task WriteTranslation_InTheLanguageOfTheOriginal_IsRefused()
    {
        var widget = Translated();
        var before = widget.Description;

        var result = widget.WriteTranslation(Description.Language, Text("Spins"));

        await Assert.That(result.Error.Code).IsEqualTo(TranslatedText.SameLanguageCode);
        await Assert.That(widget.Description).IsEqualTo(before);
    }

    [Test]
    public async Task DeleteTranslation_ForgetsIt_AndOneThatIsNotThereIsNoError()
    {
        var widget = Translated();

        Result[] results = [widget.DeleteTranslation(Spanish), widget.DeleteTranslation(Spanish)];

        await Assert.That(results.All(result => result.IsSuccess)).IsTrue();
        await Assert.That(widget.Description).IsEqualTo(Description);
    }

    [Test]
    public async Task RequestCalibration_WhenActive_StartsOneAttempt()
    {
        var widget = new WidgetBuilder().Build();

        var attempt = widget.RequestCalibration(Now);
        var second = widget.RequestCalibration(Now);

        await Assert.That(widget.Calibration).IsEqualTo(WidgetCalibration.Running);
        await Assert
            .That(widget.DomainEvents.Single())
            .IsEqualTo(new WidgetCalibrationRequested(widget.Id, attempt.Value, Now));
        await Assert.That(second.Error.Code).IsEqualTo(WidgetErrors.CalibrationRunningCode);
    }

    [Test]
    public async Task CompleteCalibration_OfARunningOne_RaisesWidgetCalibrated()
    {
        var widget = new WidgetBuilder().Build();
        var requested = widget.RequestCalibration(Now);

        var completed = widget.CompleteCalibration();

        await Assert.That(requested.IsSuccess && completed.IsSuccess).IsTrue();
        await Assert.That(widget.Calibration).IsEqualTo(WidgetCalibration.Calibrated);
        await Assert.That(widget.DomainEvents[^1]).IsEqualTo(new WidgetCalibrated(widget.Id));
    }

    [Test]
    public async Task AbandonCalibration_LetsTheWidgetBeCalibratedAgain()
    {
        var widget = new WidgetBuilder().Build();
        var first = widget.RequestCalibration(Now);

        var abandoned = widget.AbandonCalibration();
        var second = widget.RequestCalibration(Now);

        await Assert.That(abandoned.IsSuccess && second.IsSuccess).IsTrue();
        await Assert.That(second.Value).IsNotEqualTo(first.Value);
    }

    [Test]
    public async Task EndingACalibration_ThatIsNotRunning_ReturnsNotRunning()
    {
        var widget = new WidgetBuilder().Build();

        var completed = widget.CompleteCalibration();

        await Assert.That(completed.Error.Code).IsEqualTo(WidgetErrors.CalibrationNotRunningCode);
        await Assert.That(widget.DomainEvents).IsEmpty();
    }

    private static Widget Translated()
    {
        var widget = new WidgetBuilder().Build();
        Result[] steps = [widget.Describe(Description), widget.WriteTranslation(Spanish, Text("Mueve una cadena"))];
        return steps.All(step => step.IsSuccess)
            ? widget
            : throw new InvalidOperationException("It was not translated.");
    }

    private static TranslatedText Describing(string text) =>
        TranslatedText.Write(Locale.Create("en").Value, Text(text), TranslationMode.Automatic);

    private static TranslatableText Text(string value) => TranslatableText.Create(value).Value;
}
