using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class SagaTimeoutAnalyzerTests
{
    private const string Template = """
        internal sealed record Started(Guid Id) : IInternalMessage;
        internal sealed record Answered(Guid Id) : IInternalMessage;
        internal sealed record TimedOut : IInternalMessage;
        internal sealed record Ask(Guid Id);
        internal sealed class SampleState : Frappe.Platform.Application.Abstractions.Sagas.SagaState
        {
            public Guid Key { get; set; }
        }

        internal sealed class SampleSaga
            : Frappe.Platform.Application.Abstractions.Sagas.Saga<SampleState>,
                Frappe.Platform.Application.Abstractions.Sagas.IStartedBy<Started>,
                Frappe.Platform.Application.Abstractions.Sagas.IHandles<Answered>
                TIMEOUTS
        {
            public ValueTask<Result> Handle(
                Started message,
                Frappe.Platform.Application.Abstractions.Sagas.SagaContext context,
                CancellationToken cancellationToken)
            {
                START
                return ValueTask.FromResult(Result.Success);
            }

            public ValueTask<Result> Handle(
                Answered message,
                Frappe.Platform.Application.Abstractions.Sagas.SagaContext context,
                CancellationToken cancellationToken)
            {
                ANSWER
                return ValueTask.FromResult(Result.Success);
            }

            public ValueTask<Result> Timeout(
                TimedOut timeout,
                Frappe.Platform.Application.Abstractions.Sagas.SagaContext context,
                CancellationToken cancellationToken) => ValueTask.FromResult(Result.Success);

            protected override void Correlate(
                Frappe.Platform.Application.Abstractions.Sagas.SagaCorrelation<SampleState> by) { }

            private static void AskAndWait(Frappe.Platform.Application.Abstractions.Sagas.SagaContext context)
            {
                context.Send(new Ask(Guid.Empty));
                Wait(context);
            }

            private static void Wait(Frappe.Platform.Application.Abstractions.Sagas.SagaContext context) =>
                context.RequestTimeout(new TimedOut(), TimeSpan.FromMinutes(1));
        }
        """;

    private const string Handled = ", Frappe.Platform.Application.Abstractions.Sagas.IHandlesTimeout<TimedOut>";

    [Test]
    [Arguments("", "context.Complete();")]
    [Arguments("context.Send(new Ask(message.Id));", "context.Complete();")]
    [Arguments("Wait(context);", "context.Send(new Ask(message.Id));")]
    public async Task StepThatWaitsWithNoTimeout_ReportsEndlessWait(string onStart, string onAnswer)
    {
        var diagnostics = await RunAsync(Handled, onStart, onAnswer);

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1008"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("Wait(context);", "")]
    [Arguments("AskAndWait(context);", "context.Complete();")]
    [Arguments("context.Complete();", "AskAndWait(context);")]
    [Arguments("Wait(context);", "context.Send(new Ask(message.Id)); context.Complete();")]
    public async Task EveryWaitWithATimeout_ReportsNothing(string onStart, string onAnswer)
    {
        var diagnostics = await RunAsync(Handled, onStart, onAnswer);

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task RequestedTimeoutThatNothingHandles_ReportsUnhandledTimeout()
    {
        var diagnostics = await RunAsync(timeouts: string.Empty, "Wait(context);", "context.Complete();");

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1009"], CollectionOrdering.Matching);
    }

    private static Task<IReadOnlyList<string>> RunAsync(string timeouts, string onStart, string onAnswer) =>
        AnalyzerRunner.RunAsync<SagaTimeoutAnalyzer>(
            Template
                .Replace("TIMEOUTS", timeouts, StringComparison.Ordinal)
                .Replace("START", onStart, StringComparison.Ordinal)
                .Replace("ANSWER", onAnswer, StringComparison.Ordinal)
        );
}
