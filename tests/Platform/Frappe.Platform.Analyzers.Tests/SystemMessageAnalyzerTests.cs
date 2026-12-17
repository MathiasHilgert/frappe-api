using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class SystemMessageAnalyzerTests
{
    private const string Messages = """
        [System]
        internal sealed record GetSampleSummary(Guid Id) : IQuery<Result<string>>;

        [Public]
        internal sealed record GetSample(Guid Id) : IQuery<Result<string>>;

        """;

    [Test]
    public async Task Endpoint_InjectingTheHandlerOfASystemMessage_ReportsIt()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<SystemMessageAnalyzer>(Messages + Endpoint("GetSampleSummary"));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1010"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Endpoint_InjectingTheHandlerOfAnOrdinaryMessage_ReportsNothing()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<SystemMessageAnalyzer>(Messages + Endpoint("GetSample"));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task EndpointMethod_TakingTheHandlerOfASystemMessage_ReportsIt()
    {
        const string Source = """
            internal sealed class SampleEndpoint : Frappe.Platform.Http.IEndpoint
            {
                public void Map(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app) { }

                private static Task RunAsync(IQueryHandler<GetSampleSummary, Result<string>> handler) => Task.CompletedTask;
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<SystemMessageAnalyzer>(Messages + Source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1010"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Facade_InjectingTheHandlerOfASystemMessage_ReportsNothing()
    {
        const string Source = """
            internal sealed class SamplesFacade(IQueryHandler<GetSampleSummary, Result<string>> handler)
            {
                public ValueTask<Result<string>> GetAsync(Guid id, CancellationToken cancellationToken) =>
                    handler.Handle(new(id), cancellationToken);
            }
            """;

        var diagnostics = await AnalyzerRunner.RunAsync<SystemMessageAnalyzer>(Messages + Source);

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Endpoint(string message) => $$"""
        internal sealed class SampleEndpoint : Frappe.Platform.Http.IEndpoint
        {
            public void Map(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app)
            {
                var run = async (IQueryHandler<{{message}}, Result<string>> handler, CancellationToken cancellationToken) =>
                    await handler.Handle(new(Guid.NewGuid()), cancellationToken);
            }
        }
        """;
}
