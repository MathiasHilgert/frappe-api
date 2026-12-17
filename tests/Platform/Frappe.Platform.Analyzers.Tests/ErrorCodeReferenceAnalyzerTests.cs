using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class ErrorCodeReferenceAnalyzerTests
{
    private const string Errors = """
        internal static class SampleErrors
        {
            public const string AlreadyOpenCode = "samples.sample.already_open";
            public const string NotFoundCode = "samples.sample.not_found";
            public const string Unrelated = "samples.sample.unrelated";
        }

        """;

    [Test]
    public async Task Subscriber_ReferencingErrorCodeConstants_ReportsNothing()
    {
        const string Source = """
            [Frappe.Platform.Messaging.AlreadyHandled(SampleErrors.AlreadyOpenCode)]
            [Frappe.Platform.Messaging.RetryOn(SampleErrors.NotFoundCode)]
            internal sealed class SampleSubscriber;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ErrorCodeReferenceAnalyzer>(Errors + Source);

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task AlreadyHandled_WithALiteral_ReportsUnknownErrorCode()
    {
        const string Source = """
            [Frappe.Platform.Messaging.AlreadyHandled("samples.sample.already_opne")]
            internal sealed class SampleSubscriber;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ErrorCodeReferenceAnalyzer>(Errors + Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1007"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RetryOn_WithALiteral_ReportsUnknownErrorCode()
    {
        const string Source = """
            [Frappe.Platform.Messaging.RetryOn("samples.sample.not_found")]
            internal sealed class SampleSubscriber;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ErrorCodeReferenceAnalyzer>(Errors + Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1007"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RetryOn_WithAConstantThatIsNotAnErrorCode_ReportsUnknownErrorCode()
    {
        const string Source = """
            [Frappe.Platform.Messaging.RetryOn(SampleErrors.Unrelated)]
            internal sealed class SampleSubscriber;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<ErrorCodeReferenceAnalyzer>(Errors + Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1007"], CollectionOrdering.Matching);
    }
}
