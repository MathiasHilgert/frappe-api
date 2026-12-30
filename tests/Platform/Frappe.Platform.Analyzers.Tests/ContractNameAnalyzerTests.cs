using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class ContractNameAnalyzerTests
{
    [Test]
    public async Task Names_WithGrammarAndDeclaringModule_ReportNothing()
    {
        const string Source = """
            [Permission("samples.sample.rename")]
            internal sealed record RenameSample(string Name) : ICommand<Result>;

            [Event("samples.sample.renamed")]
            public sealed record SampleRenamedV1(Guid SampleId) : IIntegrationEvent;

            [Command("samples.sample.archive")]
            public sealed record ArchiveSampleV1(Guid SampleId) : IIntegrationCommand;

            [Metric("samples.sample.renamed")]
            internal sealed record SampleRenamed(Guid SampleId) : IDomainEvent;

            internal static class SampleErrors
            {
                public const string NotFoundCode = "samples.sample.not_found";

                public static readonly Error NotFound = Error.NotFound(NotFoundCode, "Sample was not found.");
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(Source);

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("samples.sample")]
    [Arguments("samples.sample.rename.now")]
    [Arguments("Samples.Sample.Rename")]
    [Arguments("samples.sample.re-name")]
    [Arguments("samples..rename")]
    public async Task Permission_OutsideTheGrammar_ReportsGrammar(string name)
    {
        var source = $$"""
            [Permission("{{name}}")]
            internal sealed record RenameSample(string Name) : ICommand<Result>;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1002"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("NotFound", "")]
    [Arguments("Forbidden", "")]
    [Arguments("TooSoon", ", TimeSpan.FromMinutes(1)")]
    public async Task ErrorCode_OfAnotherModule_ReportsModule_WhateverItsKind(string kind, string more)
    {
        var source = $$"""
            internal static class SampleErrors
            {
                public static readonly Error Refused = Error.{{kind}}("others.sample.refused", "It was refused."{{more}});
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1003"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Event_FromAnotherModule_ReportsModule()
    {
        const string Source = """
            [Event("others.sample.renamed")]
            public sealed record SampleRenamedV1(Guid SampleId) : IIntegrationEvent;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(Source, "Frappe.Samples.Contracts");

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1003"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ErrorCode_OutsideTheGrammar_ReportsGrammar()
    {
        const string Source = """
            internal static class SampleErrors
            {
                public static readonly Error NotFound = Error.NotFound("SampleNotFound", "Sample was not found.");
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1002"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ErrorCode_ThatIsNotAConstant_ReportsGrammar()
    {
        const string Source = """
            internal static class SampleErrors
            {
                public static Error NotFound(string code) => Error.NotFound(code, "Sample was not found.");
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1002"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ErrorCode_FromAnotherModule_ReportsModule()
    {
        const string Source = """
            internal static class SampleErrors
            {
                public static readonly Error NotFound = Error.NotFound("others.sample.not_found", "Sample was not found.");
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1003"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Metric_InPlatformAssembly_BelongsToThePlatformModule()
    {
        const string Source = """
            [Metric("samples.sample.renamed")]
            internal sealed record SampleRenamed(Guid SampleId) : IDomainEvent;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ContractNameAnalyzer>(Source, "Frappe.Platform.Messaging");

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1003"], CollectionOrdering.Matching);
    }
}
