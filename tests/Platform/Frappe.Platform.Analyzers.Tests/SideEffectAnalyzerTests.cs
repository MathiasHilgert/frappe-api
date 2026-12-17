using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class SideEffectAnalyzerTests
{
    private const string Template = """
        internal interface ISampleGateway
        {
            [SideEffect]
            Task<bool> ChargeAsync(Guid id, CancellationToken cancellationToken);

            Task<bool> QuoteAsync(Guid id, CancellationToken cancellationToken);
        }

        internal sealed class SampleGateway : ISampleGateway
        {
            public Task<bool> ChargeAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(true);

            public Task<bool> QuoteAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(true);
        }

        [Public]
        internal sealed record ChargeSample(Guid Id) : ICommand<Result>;

        ATTRIBUTE
        internal sealed class ChargeSampleHandler(GATEWAY gateway) : ICommandHandler<ChargeSample, Result>
        {
            public async ValueTask<Result> Handle(ChargeSample command, CancellationToken cancellationToken)
            {
                await gateway.METHOD(command.Id, cancellationToken);
                return Result.Success;
            }
        }
        """;

    [Test]
    [Arguments("ISampleGateway")]
    [Arguments("SampleGateway")]
    public async Task SideEffect_CalledFromHandlerInsideUnitOfWork_ReportsSideEffect(string gateway)
    {
        var source = Source(attribute: string.Empty, gateway, method: "ChargeAsync");

        var diagnostics = await AnalyzerRunner.RunAsync<SideEffectAnalyzer>(source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1006"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task SideEffect_CalledFromExternalEffectHandler_ReportsNothing()
    {
        var source = Source(attribute: "[ExternalEffect]", gateway: "ISampleGateway", method: "ChargeAsync");

        var diagnostics = await AnalyzerRunner.RunAsync<SideEffectAnalyzer>(source);

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task ReadOnlyGatewayCall_FromHandlerInsideUnitOfWork_ReportsNothing()
    {
        var source = Source(attribute: string.Empty, gateway: "ISampleGateway", method: "QuoteAsync");

        var diagnostics = await AnalyzerRunner.RunAsync<SideEffectAnalyzer>(source);

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Source(string attribute, string gateway, string method) =>
        Template
            .Replace("ATTRIBUTE", attribute, StringComparison.Ordinal)
            .Replace("GATEWAY", gateway, StringComparison.Ordinal)
            .Replace("METHOD", method, StringComparison.Ordinal);
}
