using Frappe.Translations.Contracts;
using Frappe.Translations.Presentation;

namespace Frappe.Translations.UnitTests.Requests;

/// <summary>What is taken away may have to be forgotten: withdrawing its translation keeps no copy of it.</summary>
public sealed class WithdrawalTests
{
    private static readonly BatchLimits Limits = new(50, 1024);
    private static readonly TextToTranslate Flan = new("1", "Flan", "Nombre de un plato", ["Categoría: Postres"]);

    [Test]
    public async Task RequestForNoLanguage_KeepsNothingOfItsTexts_AndMayBringNone()
    {
        await Assert.That(Requested.Batch("es", [], [Flan], Limits).Value.Texts).IsEmpty();
        await Assert.That(Requested.Batch("es", [], [], Limits).Value.Texts).IsEmpty();
        await Assert.That(Requested.Batch("nope nope", [], [], Limits).IsFailure).IsTrue();
    }

    [Test]
    public async Task RequestForEveryLanguageOrSome_BringsATextAtLeast()
    {
        Locale english = Locale.Create("en").Value;

        await Assert.That(Requested.Batch("es", null, [], Limits).Error.Code).IsEqualTo(TextBatch.EmptyCode);
        await Assert.That(Requested.Batch("es", [english], [], Limits).Error.Code).IsEqualTo(TextBatch.EmptyCode);
        await Assert.That(Requested.Batch("es", null, [Flan], Limits).Value.Texts).Count().IsEqualTo(1);
    }
}
