using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class FromStorageAnalyzerTests
{
    private const string Source = """
        internal sealed record SampleName : IValueObject<string>
        {
            private SampleName(string value) => Value = value;

            public string Value { get; }

            public static SampleName FromStorage(string value) => new(value);

            public static SampleName Trimmed(string value) => FromStorage(value.Trim());
        }

        internal static class Samples
        {
            public static SampleName Name(string text) => SampleName.FromStorage(text);

            public static Func<string, SampleName> Reader => SampleName.FromStorage;
        }
        """;

    [Test]
    [Arguments("Frappe.Samples.Domain")]
    [Arguments("Frappe.Samples.Application")]
    [Arguments("Frappe.Samples.Presentation")]
    public async Task FromStorage_InAnyOtherLayer_ReportsItHoweverItIsUsed(string assembly)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<FromStorageAnalyzer>(Source, assembly);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1013", "FRAPPE1013"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("Frappe.Samples.Infrastructure")]
    [Arguments("Frappe.Samples.UnitTests")]
    public async Task FromStorage_WhereStorageIsRead_ReportsNothing(string assembly)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<FromStorageAnalyzer>(Source, assembly);

        await Assert.That(diagnostics).IsEmpty();
    }
}
