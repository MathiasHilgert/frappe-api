using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class MetricLabelAnalyzerTests
{
    private const string Event = """
        internal enum Channel { Counter, Delivery }

        [Metric("samples.sample.sold", Labels = [LABEL])]
        internal sealed record SampleSold(Guid SampleId, Guid TenantId, Channel Channel, bool Gift, string Note)
            : IDomainEvent;
        """;

    [Test]
    [Arguments("nameof(Channel)")]
    [Arguments("nameof(Gift)")]
    public async Task Label_OnEnumOrBoolProperty_ReportsNothing(string label)
    {
        var source = Event.Replace("LABEL", label, StringComparison.Ordinal);

        var diagnostics = await AnalyzerRunner.RunAsync<MetricLabelAnalyzer>(source);

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("nameof(TenantId)")]
    [Arguments("nameof(SampleId)")]
    [Arguments("\"tenant_id\"")]
    [Arguments("nameof(Note)")]
    [Arguments("\"Missing\"")]
    public async Task Label_ThatIsUnboundedOrUnknown_ReportsUnboundedLabel(string label)
    {
        var source = Event.Replace("LABEL", label, StringComparison.Ordinal);

        var diagnostics = await AnalyzerRunner.RunAsync<MetricLabelAnalyzer>(source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1004"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Metric_WithoutLabels_ReportsNothing()
    {
        const string Source = """
            [Metric("samples.sample.sold")]
            internal sealed record SampleSold(Guid SampleId) : IDomainEvent;
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<MetricLabelAnalyzer>(Source);

        await Assert.That(diagnostics).IsEmpty();
    }
}
