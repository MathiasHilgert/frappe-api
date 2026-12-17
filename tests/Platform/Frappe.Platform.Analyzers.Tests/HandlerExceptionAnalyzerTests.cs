using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class HandlerExceptionAnalyzerTests
{
    [Test]
    [Arguments("throw new InvalidOperationException();")]
    [Arguments("return command.Force ? throw new ArgumentException(string.Empty) : new(Result.Success);")]
    public async Task HandlerThatThrows_ReportsIt(string body)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<HandlerExceptionAnalyzer>(Handler(body));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1016"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("return new(Result.Success);")]
    [Arguments("throw new System.Diagnostics.UnreachableException();")]
    [Arguments("try { return new(Result.Success); } catch { throw; }")]
    public async Task HandlerThatReturns_ReportsNothing(string body)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<HandlerExceptionAnalyzer>(Handler(body));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task HandlerOfATest_MayThrow()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<HandlerExceptionAnalyzer>(
            Handler("throw new InvalidOperationException();"),
            "Frappe.Samples.UnitTests"
        );

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Handler(string body) => $$"""
        [Public]
        internal sealed record RenameSample(bool Force) : ICommand<Result>;

        internal sealed class RenameSampleHandler : ICommandHandler<RenameSample, Result>
        {
            public ValueTask<Result> Handle(RenameSample command, CancellationToken cancellationToken)
            {
                {{body}}
            }
        }
        """;
}
