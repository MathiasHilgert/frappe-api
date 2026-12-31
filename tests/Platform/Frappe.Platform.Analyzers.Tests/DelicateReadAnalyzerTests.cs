using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class DelicateReadAnalyzerTests
{
    [Test]
    public async Task HandlerOfADelicateRead_ThatNeverSaysWhatItShowed_IsReported()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<DelicateReadAnalyzer>(
            Handler("[Audited]", "audit.FollowsARead();")
        );

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1020"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("[Audited]", """audit.About("Sample", "7");""")]
    [Arguments("[Audited]", """if (query.Id == 7) audit.About("Sample", "7");""")]
    [Arguments("", "")]
    public async Task HandlerThatSaysIt_OrOfAReadThatIsNotDelicate_IsNot(string mark, string body) =>
        await Assert.That(await AnalyzerRunner.RunAsync<DelicateReadAnalyzer>(Handler(mark, body))).IsEmpty();

    private static string Handler(string mark, string body) => $$"""
        using Frappe.Platform.Application.Abstractions.Auditing;

        [Public]
        {{mark}}
        internal sealed record ReadSample(int Id) : IQuery<Result<string>>;

        internal sealed class ReadSampleHandler(IAuditNote audit) : IQueryHandler<ReadSample, Result<string>>
        {
            public ValueTask<Result<string>> Handle(ReadSample query, CancellationToken cancellationToken)
            {
                _ = audit;
                {{body}}
                return ValueTask.FromResult(Result.Of("read"));
            }
        }
        """;
}
