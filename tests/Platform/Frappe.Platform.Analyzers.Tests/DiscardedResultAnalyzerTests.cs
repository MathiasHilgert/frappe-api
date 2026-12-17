using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class DiscardedResultAnalyzerTests
{
    private const string Template = """
        internal sealed class Sample
        {
            private static Result Close() => Result.Success;

            private static Result<int> Count() => 1;

            private static ValueTask<Result> CloseAsync() => ValueTask.FromResult(Result.Success);

            private static Task<Result<int>> CountAsync() => Task.FromResult(Result.Of(1));

            private static void Log() { }

            public static async Task<Result> Run()
            {
                await Task.Yield();
                BODY
                return Result.Success;
            }
        }
        """;

    [Test]
    [Arguments("Close();")]
    [Arguments("Count();")]
    [Arguments("await CloseAsync();")]
    [Arguments("await CountAsync();")]
    [Arguments("CountAsync();")]
    [Arguments("_ = Close();")]
    [Arguments("_ = await CountAsync();")]
    public async Task Result_ThatIsDiscarded_ReportsDiscardedResult(string body)
    {
        var source = Template.Replace("BODY", body, StringComparison.Ordinal);

        var diagnostics = await AnalyzerRunner.RunAsync<DiscardedResultAnalyzer>(source);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1005"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("var closed = Close(); if (closed.IsFailure) return closed;")]
    [Arguments("var counted = await CountAsync(); if (counted.IsFailure) return counted.Error;")]
    [Arguments("Log();")]
    [Arguments("return await CloseAsync();")]
    public async Task Result_ThatIsUsed_ReportsNothing(string body)
    {
        var source = Template.Replace("BODY", body, StringComparison.Ordinal);

        var diagnostics = await AnalyzerRunner.RunAsync<DiscardedResultAnalyzer>(source);

        await Assert.That(diagnostics).IsEmpty();
    }
}
