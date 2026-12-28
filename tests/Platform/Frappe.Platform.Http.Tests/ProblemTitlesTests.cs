using System.Collections;
using System.Globalization;

namespace Frappe.Platform.Http.Tests;

public sealed class ProblemTitlesTests
{
    [Test]
    public async Task Title_IsFoundByCodeThenByStatus()
    {
        await Assert
            .That(ProblemTitles.Of("platform.request.idempotency_in_progress", 409, "en"))
            .IsEqualTo("Request in progress");
        await Assert.That(ProblemTitles.Of("widgets.widget.not_active", 409, "en")).IsEqualTo("Conflict");
        await Assert.That(ProblemTitles.Of(code: null, 418, "en")).IsNull();
    }

    [Test]
    [Arguments("es")]
    [Arguments("es-AR")]
    public async Task Title_FollowsTheLanguage(string locale)
    {
        await Assert.That(ProblemTitles.Of(code: null, 409, locale)).IsEqualTo("Conflicto");
    }

    [Test]
    public async Task LanguageWithNoTranslation_GetsEnglish()
    {
        await Assert.That(ProblemTitles.Of(code: null, 409, "fr")).IsEqualTo("Conflict");
    }

    [Test]
    public async Task EveryTranslation_HasEveryTitle()
    {
        await Assert.That(Keys("es")).IsEquivalentTo(Keys(string.Empty));
    }

    private static string[] Keys(string culture) =>
        [
            .. ProblemTitles
                .Resources.GetResourceSet(
                    CultureInfo.GetCultureInfo(culture),
                    createIfNotExists: true,
                    tryParents: false
                )!
                .Cast<DictionaryEntry>()
                .Select(entry => (string)entry.Key),
        ];
}
