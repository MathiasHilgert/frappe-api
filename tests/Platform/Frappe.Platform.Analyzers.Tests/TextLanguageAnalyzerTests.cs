using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class TextLanguageAnalyzerTests
{
    private const string Texts = """
        [System.CodeDom.Compiler.GeneratedCode("Microsoft.Build.Tasks.StronglyTypedResourceBuilder", "15.1.0.0")]
        internal class ReadyTexts
        {
            internal static string Title => "Ready";
        }

        internal static class Other
        {
            internal static string Title => "Ready";
        }

        """;

    [Test]
    public async Task Text_ReadWithoutALanguage_IsReported()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<TextLanguageAnalyzer>(
            Texts
                + """
                internal static class Mail
                {
                    public static string Subject() => ReadyTexts.Title;
                }
                """
        );

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1019"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NameOfAText_OrAPropertyOfAnythingElse_ReportsNothing()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<TextLanguageAnalyzer>(
            Texts
                + """
                internal static class Mail
                {
                    public static string Name() => nameof(ReadyTexts.Title);

                    public static string Subject() => Other.Title;
                }
                """
        );

        await Assert.That(diagnostics).IsEmpty();
    }
}
