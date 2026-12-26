using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class CommandPropertyAnalyzerTests
{
    private const string Entity = """


        internal sealed class Sample(SampleId id) : Entity<SampleId>(id);

        [Public]
        internal sealed record KeepSample(Sample Sample) : ICommand<Result>;
        """;

    [Test]
    [Arguments("string")]
    [Arguments("string?")]
    [Arguments("int")]
    [Arguments("decimal")]
    [Arguments("Guid")]
    [Arguments("Guid?")]
    [Arguments("object")]
    [Arguments("DateTime")]
    [Arguments("IReadOnlyList<string>")]
    [Arguments("string[]")]
    [Arguments("IReadOnlyDictionary<string, string>")]
    [Arguments("SampleDraft")]
    [Arguments("SampleInterface")]
    public async Task RawValue_InACommand_ReportsIt(string type)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<CommandPropertyAnalyzer>(Command(type));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1011"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("SampleId")]
    [Arguments("SampleId?")]
    [Arguments("SampleName")]
    [Arguments("SampleName?")]
    [Arguments("IReadOnlyList<SampleName>")]
    [Arguments("Money")]
    [Arguments("LocalizedText")]
    [Arguments("TranslatedText")]
    [Arguments("SampleKind")]
    [Arguments("bool")]
    [Arguments("DateTimeOffset")]
    [Arguments("DateOnly?")]
    public async Task ValidValue_InACommand_ReportsNothing(string type)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<CommandPropertyAnalyzer>(Command(type));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task RecordOfTheDomain_IsAllowed_AndAnEntityIsNot()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<CommandPropertyAnalyzer>(
            Command("SampleDraft") + Entity,
            "Frappe.Samples.Domain"
        );

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1011"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Query_WithARawValue_ReportsNothing()
    {
        const string Source = """
            [Public]
            internal sealed record FindSamples(string Text) : IQuery<Result<string>>;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<CommandPropertyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Command(string type) => $$"""
        internal readonly record struct SampleId(Guid Value) : IValueObject<Guid>;

        internal sealed record SampleName(string Value) : IValueObject<string>;

        internal sealed record SampleDraft(string Name);

        internal interface SampleInterface;

        internal enum SampleKind
        {
            One,
        }

        [Public]
        internal sealed record ChangeSample({{type}} Changed) : ICommand<Result>;
        """;
}
