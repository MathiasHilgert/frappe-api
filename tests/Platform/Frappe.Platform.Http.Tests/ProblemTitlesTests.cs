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
            .IsEqualTo("This is still being done");
        await Assert
            .That(ProblemTitles.Of("widgets.widget.not_active", 409, "en"))
            .IsEqualTo("This clashes with something that is already there");
        await Assert.That(ProblemTitles.Of(code: null, 418, "en")).IsNull();
    }

    [Test]
    [Arguments("es")]
    [Arguments("es-AR")]
    public async Task Title_FollowsTheLanguage(string locale)
    {
        await Assert.That(ProblemTitles.Of(code: null, 409, locale)).IsEqualTo("Esto choca con algo que ya existe");
    }

    /// <summary>A country says in another way only what it says so, and the rest as its language.</summary>
    [Test]
    [Arguments("es", "No puedes hacer esto")]
    [Arguments("es-MX", "No puedes hacer esto")]
    [Arguments("es-AR", "No podés hacer esto")]
    public async Task Title_IsSaidAsInTheCountry(string locale, string title)
    {
        await Assert.That(ProblemTitles.Of(ErrorProblems.ForbiddenCode, 403, locale)).IsEqualTo(title);
    }

    [Test]
    public async Task LanguageWithNoTranslation_GetsEnglish()
    {
        await Assert
            .That(ProblemTitles.Of(code: null, 409, "fr"))
            .IsEqualTo("This clashes with something that is already there");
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
