using System.Globalization;
using Frappe.Platform.Http;

namespace Frappe.ArchitectureTests;

/// <summary>
/// Whoever reads an error is told in their language what happened: every code has a title of its own.
/// </summary>
public sealed class ErrorTitleTests
{
    private const string Platform = "platform";
    private const string OfAStatus = "status.";

    /// <summary>A variant, such as <c>es-AR</c>, takes from its language what it does not say in another way.</summary>
    private static readonly string[] Languages = [string.Empty, "es"];

    public static IEnumerable<string> Modules() => PlatformAssemblies.ModuleNames.Append(Platform);

    [Test]
    public async Task TheCodes_AreFound()
    {
        await Assert.That(CodesOf("Widgets")).Contains("widgets.widget.not_found");
        await Assert.That(CodesOf(Platform)).Contains("platform.request.not_found");
    }

    /// <summary>One whose module is misspelled is of no module, so nobody would look for its title.</summary>
    [Test]
    public async Task EveryCode_IsOfAModule() =>
        await Assert
            .That(
                ErrorCodes.Declared.Keys.Where(code =>
                    !Modules().Contains(code.Split('.', 2)[0], StringComparer.OrdinalIgnoreCase)
                )
            )
            .IsEmpty();

    /// <summary>
    /// A code that has none is answered with the title of its status, which says nothing of what happened.
    /// </summary>
    [Test]
    [MethodDataSource(nameof(Modules))]
    public async Task EveryCode_HasATitle_InEveryLanguage(string module)
    {
        var codes = CodesOf(module);

        foreach (var language in Languages)
            await Assert.That(Untitled(codes, Titles(module, language))).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(Modules))]
    public async Task EveryTitle_IsOfACodeThatExists(string module)
    {
        foreach (var language in Languages)
            await Assert.That(WithoutACode(CodesOf(module), Titles(module, language))).IsEmpty();
    }

    /// <summary>
    /// It is read by a person, so it is one sentence with no full stop, no value and no name of the code.
    /// </summary>
    [Test]
    [MethodDataSource(nameof(Modules))]
    public async Task EveryTitle_IsAShortSentenceForAPerson(string module)
    {
        foreach (var language in Languages)
            await Assert
                .That(Titles(module, language).Where(title => !IsForAPerson(title.Value)).Select(title => title.Value))
                .IsEmpty();
    }

    /// <summary>What the search for the codes would not see.</summary>
    [Test]
    public async Task EveryError_IsMadeOfAConstantNamedAsACode()
    {
        await Assert.That(ErrorCodes.NamedOtherwise).IsEmpty();
    }

    [Test]
    public async Task CodeWithNoTitle_AndTitleWithNoCode_AreFound()
    {
        string[] codes = ["orders.order.not_found", "orders.order.not_open"];
        Dictionary<string, string> titles = new(StringComparer.Ordinal)
        {
            ["orders.order.not_found"] = "The order was not found",
            ["orders.order.gone"] = "The order is gone",
        };

        await Assert.That(Untitled(codes, titles)).IsEquivalentTo(["orders.order.not_open"]);
        await Assert.That(WithoutACode(codes, titles)).IsEquivalentTo(["orders.order.gone"]);
    }

    [Test]
    [Arguments("The order was not found", true)]
    [Arguments("The order was not found.", false)]
    [Arguments("the order was not found", false)]
    [Arguments("The order {0} was not found", false)]
    [Arguments("The field ends_at is missing", false)]
    [Arguments("[es] The order was not found", false)]
    public async Task TitleForAPerson_IsRecognized(string title, bool isForAPerson) =>
        await Assert.That(IsForAPerson(title)).IsEqualTo(isForAPerson);

    private static string[] CodesOf(string module) =>
        [.. ErrorCodes.Declared.Keys.Where(code => code.StartsWith(module + ".", StringComparison.OrdinalIgnoreCase))];

    private static string[] Untitled(IEnumerable<string> codes, Dictionary<string, string> titles) =>
        [.. codes.Where(code => !titles.ContainsKey(code))];

    private static string[] WithoutACode(string[] codes, Dictionary<string, string> titles) =>
        [.. titles.Keys.Except(codes, StringComparer.Ordinal)];

    private static bool IsForAPerson(string title) =>
        title is [var first, .., not '.']
        && char.IsUpper(first)
        && title.Length <= 80
        && !title.AsSpan().ContainsAny("{}_");

    private static Dictionary<string, string> Titles(string module, string language)
    {
        if (!string.Equals(module, Platform, StringComparison.Ordinal))
        {
            var application = System.Reflection.Assembly.Load($"Frappe.{module}.Application");
            return TextFile.ReadOrEmpty(application, $"Frappe.{module}.Application.{module}ErrorTexts", language);
        }

        // The title of a status is the one of the code that a request with that status is given.
        var titles = TextFile.ReadOrEmpty(PlatformAssemblies.Http, "Frappe.Platform.Http.ProblemTitles", language);
        foreach (
            var (name, title) in titles
                .Where(title => title.Key.StartsWith(OfAStatus, StringComparison.Ordinal))
                .ToList()
        )
        {
            titles.Remove(name);
            var status = int.Parse(name.AsSpan(OfAStatus.Length), CultureInfo.InvariantCulture);
            titles.TryAdd(ErrorProblems.CodeOf(status), title);
        }

        return titles;
    }
}
