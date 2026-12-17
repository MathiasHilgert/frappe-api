using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class EmptyTypedIdAnalyzerTests
{
    [Test]
    [Arguments("default")]
    [Arguments("default(SampleId)")]
    [Arguments("new SampleId()")]
    [Arguments("new()")]
    [Arguments("new(Guid.Empty)")]
    [Arguments("new SampleId(default)")]
    [Arguments("new(new Guid())")]
    public async Task EmptyId_ReportsIt(string value)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<EmptyTypedIdAnalyzer>(Id(value));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1012"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("new(Guid.CreateVersion7())")]
    [Arguments("SampleId.New()")]
    [Arguments("new(known)")]
    public async Task IdOfSomething_ReportsNothing(string value)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<EmptyTypedIdAnalyzer>(Id(value));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task OtherEmptyValues_ReportNothing()
    {
        const string Source = """
            internal static class Samples
            {
                public static Guid None => Guid.Empty;

                public static TimeSpan Zero => default;
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<EmptyTypedIdAnalyzer>(Source);

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Id(string value) => $$"""
        internal readonly record struct SampleId(Guid Value) : IValueObject<Guid>
        {
            public static SampleId New() => new(Guid.CreateVersion7());
        }

        internal static class Samples
        {
            public static SampleId Make(Guid known)
            {
                SampleId id = {{value}};
                return id;
            }
        }
        """;
}
