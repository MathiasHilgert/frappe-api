using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class PersonalDataAnalyzerTests
{
    private const string Types = """
        [Personal]
        internal sealed record SampleEmail(string Value) : IValueObject<string>;

        internal sealed record SampleCreated(Guid Id, SampleEmail Email) : IDomainEvent;

        [Event("samples.sample.created")]
        public sealed record SampleCreatedV1(Guid Id, string Text) : IIntegrationEvent;

        [Command("samples.sample.greet")]
        public sealed record GreetSampleV1(Guid Id, string Text) : IIntegrationCommand;

        [Frappe.Platform.Application.Abstractions.Messaging.InternalMessage("sample.greeted")]
        internal sealed record SampleGreeted(Guid Id, string Text) : IInternalMessage;

        """;

    [Test]
    public async Task PublisherThatReadsAPersonalValue_ReportsIt()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<PersonalDataAnalyzer>(
            Types + Publisher("domainEvent.Email.Value")
        );

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1015"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task PublisherThatMapsOnlyTheId_ReportsNothing()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<PersonalDataAnalyzer>(Types + Publisher("string.Empty"));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("SampleCreatedV1")]
    [Arguments("GreetSampleV1")]
    [Arguments("SampleGreeted")]
    public async Task MessageBuiltFromAPersonalValue_ReportsIt(string message)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<PersonalDataAnalyzer>(Types + Sender(message, "email.Value"));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1015"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnythingElseBuiltFromAPersonalValue_ReportsNothing()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<PersonalDataAnalyzer>(Types + Sender("SampleCreated", "email"));

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Publisher(string text) => $$"""
        internal sealed class SampleCreatedPublisher
            : Frappe.Platform.Application.Abstractions.Messaging.IPublisher<SampleCreated, SampleCreatedV1>
        {
            public SampleCreatedV1 Map(SampleCreated domainEvent) => new(domainEvent.Id, {{text}});
        }
        """;

    private static string Sender(string message, string text) => $$"""
        internal static class Samples
        {
            public static object Make(SampleEmail email) => new {{message}}(Guid.NewGuid(), {{text}});
        }
        """;
}
