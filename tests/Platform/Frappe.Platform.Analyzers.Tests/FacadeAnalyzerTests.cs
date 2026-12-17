using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class FacadeAnalyzerTests
{
    [Test]
    [Arguments("void")]
    [Arguments("Task")]
    [Arguments("ValueTask<Result>")]
    [Arguments("Result")]
    [Arguments("ValueTask<string>")]
    public async Task MethodWithNoData_ReportsIt(string returns)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<FacadeAnalyzer>(Facade("ISamplesFacade", returns));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1014"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("ValueTask<Result<string>>")]
    [Arguments("Task<Result<string>>")]
    [Arguments("Result<string>")]
    public async Task MethodThatReads_ReportsNothing(string returns)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<FacadeAnalyzer>(Facade("ISamplesFacade", returns));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task AnyOtherInterface_ReportsNothing()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<FacadeAnalyzer>(Facade("ISampleGateway", "Task"));

        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Facade(string name, string returns) => $$"""
        public interface {{name}}
        {
            {{returns}} Use(Guid id);
        }
        """;
}
