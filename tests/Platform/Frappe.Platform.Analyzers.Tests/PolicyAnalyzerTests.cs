using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class PolicyAnalyzerTests
{
    [Test]
    public async Task Command_WithExactlyOnePolicy_ReportsNothing()
    {
        const string Source = """
            [Permission("samples.sample.rename"), StepUp]
            internal sealed record RenameSample(string Name) : ICommand<Result>;

            [Public]
            internal sealed record GetSample(Guid Id) : IQuery<Result<string>>;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<PolicyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task Command_WithoutPolicy_ReportsPolicyCount()
    {
        const string Source = "internal sealed record RenameSample(string Name) : ICommand<Result>;";

        var diagnostics = await AnalyzerRunner.RunAsync<PolicyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1001"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Query_WithoutPolicy_ReportsPolicyCount()
    {
        const string Source = "internal sealed record GetSample(Guid Id) : IQuery<Result<string>>;";

        var diagnostics = await AnalyzerRunner.RunAsync<PolicyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1001"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Command_WithTwoPolicies_ReportsPolicyCount()
    {
        const string Source = """
            [Permission("samples.sample.rename"), Public]
            internal sealed record RenameSample(string Name) : ICommand<Result>;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<PolicyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1001"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task StepUp_AnywhereButOnTheMessage_IsReported()
    {
        const string Source = """
            [StepUp]
            internal abstract record Delicate : ICommand<Result>;

            [Public]
            internal sealed record RenameSample(string Name) : Delicate;

            [StepUp]
            internal sealed class RenameSampleEndpoint;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<PolicyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1018", "FRAPPE1018"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task TypeThatIsNotAMessage_WithoutPolicy_ReportsNothing()
    {
        const string Source = "internal sealed record SampleResponse(string Name);";

        var diagnostics = await AnalyzerRunner.RunAsync<PolicyAnalyzer>(Source);

        await Assert.That(diagnostics).IsEmpty();
    }
}
