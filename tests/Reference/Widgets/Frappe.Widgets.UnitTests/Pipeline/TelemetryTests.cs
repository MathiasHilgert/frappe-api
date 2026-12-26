using System.Diagnostics;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Testing;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>What whoever runs the platform sees of a trigger: its span, its measures and its logs.</summary>
public sealed class TelemetryTests
{
    /// <summary>The category an operator filters the logs of the pipeline by.</summary>
    private const string Category = "Frappe.Platform.Triggers.Internal.TriggerPipeline";

    public static IEnumerable<Func<(Error? Error, string Outcome, string Fault, string Code)>> Endings() =>
        [
            () => (null, "Succeeded", "false", string.Empty),
            () => (WidgetErrors.NoParts, "Failed", "false", WidgetErrors.NoParts.Code),
            () => (Error.Forbidden("widgets.test.refused", "Refused."), "Forbidden", "false", "widgets.test.refused"),
            () => (PlatformErrors.DependencyUnavailable, "Failed", "true", PlatformErrors.DependencyUnavailableCode),
        ];

    [Test]
    [MethodDataSource(nameof(Endings))]
    public async Task Run_IsMeasuredAndTraced_AsItEnded(Error? error, string outcome, string fault, string code)
    {
        await using var harness = new PipelineHarness();
        using MetricRecorder runs = new("frappe.platform.trigger.runs");
        using RecordedSpans spans = new();

        await RunAsync(harness, Traced(spans), () => error is null ? Result.Success : Result.Failure(error));

        var measured = runs.Measurements.Single().Labels;
        await Assert.That(measured["frappe.trigger.outcome"]).IsEqualTo(outcome);
        await Assert.That(measured["frappe.trigger.fault"]).IsEqualTo(fault);
        await Assert.That(measured["frappe.error.code"]).IsEqualTo(code);
        var span = spans.Spans.Single();
        await Assert.That(span.GetTagItem("frappe.trigger.outcome")).IsEqualTo(outcome);
        await Assert.That(span.Status).IsEqualTo(error is null ? ActivityStatusCode.Unset : ActivityStatusCode.Error);
        await Assert.That(span.StatusDescription).IsEqualTo(error?.Code);
    }

    [Test]
    public async Task FaultOfThePlatform_IsMeasuredWithItsCode()
    {
        await using var harness = new PipelineHarness();
        harness.Health.Down.Add(typeof(IWidgetRepository));
        using MetricRecorder runs = new("frappe.platform.trigger.runs");

        await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleCheckedWidget, AssembleWidgetHandler>()
        );

        var measured = runs.Measurements.Single().Labels;
        await Assert.That(measured["frappe.trigger.outcome"]).IsEqualTo("Failed");
        await Assert.That(measured["frappe.trigger.fault"]).IsEqualTo("true");
        await Assert.That(measured["frappe.error.code"]).IsEqualTo(PlatformErrors.DependencyUnavailableCode);
    }

    [Test]
    public async Task RetriedRun_IsMeasuredAndTracedOnce()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitFailures = 1;
        using MetricRecorder runs = new("frappe.platform.trigger.runs");
        using RecordedSpans spans = new();

        await RunAsync(harness, Traced(spans), () => Result.Success);

        await Assert.That(runs.Measurements.Count).IsEqualTo(1);
        await Assert.That(spans.Spans.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(TriggerKind.Endpoint, ActivityKind.Server)]
    [Arguments(TriggerKind.Subscriber, ActivityKind.Consumer)]
    [Arguments(TriggerKind.Saga, ActivityKind.Consumer)]
    [Arguments(TriggerKind.Job, ActivityKind.Internal)]
    public async Task Span_ContinuesTheTraceItCameWith_AndNamesTheOperation(TriggerKind kind, ActivityKind expected)
    {
        await using var harness = new PipelineHarness();
        using RecordedSpans spans = new();
        Guid? operation = null;

        await harness.Pipeline.RunAsync(
            Traced(spans, kind),
            (scope, _) =>
            {
                operation = scope.Services.GetRequiredService<ITriggerContext>().OperationId;
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        var span = spans.Spans.Single();
        await Assert.That(span.Kind).IsEqualTo(expected);
        await Assert.That(span.DisplayName).IsEqualTo(nameof(AssembleWidgetHandler));
        await Assert.That(span.ParentId).IsEqualTo(spans.TraceParent);
        await Assert.That(span.GetTagItem("frappe.operation.id")).IsEqualTo(operation!.Value.ToString("D"));
    }

    [Test]
    public async Task Exception_IsOnTheSpanByItsType_AndLogged()
    {
        await using var harness = new PipelineHarness();
        using RecordedSpans spans = new();

        var run = async () =>
            await RunAsync(harness, Traced(spans), () => throw new InvalidOperationException("A bug."));

        await Assert.That(run).Throws<InvalidOperationException>();
        var span = spans.Spans.Single();
        await Assert.That(span.Status).IsEqualTo(ActivityStatusCode.Error);
        await Assert.That(span.StatusDescription).IsEqualTo(nameof(InvalidOperationException));
        await Assert.That(Logged(harness)).IsEquivalentTo([LogLevel.Error], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CallerThatLeaves_IsOnTheSpan_AndNotLogged()
    {
        await using var harness = new PipelineHarness();
        using RecordedSpans spans = new();
        using CancellationTokenSource caller = new();

        var run = async () =>
            await harness.Pipeline.RunAsync<Result>(
                Traced(spans),
                async (_, token) =>
                {
                    await caller.CancelAsync();
                    token.ThrowIfCancellationRequested();
                    return Result.Success;
                },
                value => TriggerVerdict.Of(value),
                caller.Token
            );

        await Assert.That(run).Throws<OperationCanceledException>();
        var span = spans.Spans.Single();
        await Assert.That(span.GetTagItem("frappe.trigger.outcome")).IsEqualTo("Cancelled");
        await Assert.That(span.Status).IsEqualTo(ActivityStatusCode.Unset);
        await Assert.That(Logged(harness)).IsEmpty();
    }

    [Test]
    public async Task Logs_TellAFaultOfOursFromAFailureOfTheCaller_AndSayNothingOfASuccess()
    {
        await using var harness = new PipelineHarness();
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>();

        await RunAsync(harness, invocation, () => Result.Success);
        await Assert.That(Logged(harness)).IsEmpty();

        await RunAsync(harness, invocation, () => Result.Failure(WidgetErrors.NoParts));
        await RunAsync(harness, invocation, () => Result.Failure(PlatformErrors.DependencyUnavailable));
        harness.Authorizer.Granted.Clear();
        await RunAsync(harness, invocation, () => Result.Success);
        harness.Authorizer.Throws = true;
        await RunAsync(harness, invocation, () => Result.Success);

        // The failure of the caller, the fault, the refusal, and then the broken authorizer and what it refused.
        await Assert
            .That(Logged(harness))
            .IsEquivalentTo(
                [LogLevel.Information, LogLevel.Error, LogLevel.Warning, LogLevel.Error, LogLevel.Warning],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task WhatStopsARunBeforeItsHandler_IsLoggedByName()
    {
        await using var harness = new PipelineHarness();
        harness.Health.Down.Add(typeof(IWidgetRepository));
        harness.Audit.IsDown = true;
        var message = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(
            TestPrincipal.System,
            TriggerKind.Subscriber
        );

        await RunAsync(harness, PipelineHarness.Invocation<AssembleCheckedWidget, AssembleWidgetHandler>(), () =>
            Result.Success
        );
        await RunAsync(harness, PipelineHarness.Invocation<ReadDelicateWidgets, AssembleWidgetHandler>(), () =>
            Result.Success
        );
        await RunAsync(
            harness,
            message with
            {
                Descriptor = message.Descriptor with { KeyRetention = TimeSpan.FromHours(1) },
                MessageId = "message-1",
                SentAt = WidgetBuilder.Now.AddHours(-2),
            },
            () => Result.Success
        );

        var logged = harness
            .Logs.Entries.Where(entry => string.Equals(entry.Category, Category, StringComparison.Ordinal))
            .Select(entry => entry.Message)
            .ToList();
        await Assert
            .That(logged)
            .Contains("Trigger AssembleWidgetHandler did not run: IWidgetRepository is out of reach.");
        await Assert
            .That(logged)
            .Contains(
                "AssembleWidgetHandler read what it was asked for and did not answer: the audit could not say who asked."
            );
        await Assert
            .That(logged.Any(line => line.Contains("refused message message-1", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Language_IsTheOneOfTheCaller_AndOtherwiseTheDefault()
    {
        await using var harness = new PipelineHarness();
        List<Locale> spoken = [];
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>();

        foreach (var locale in new[] { Locale.Create("pt-BR").Value, null })
        {
            await harness.Pipeline.RunAsync(
                invocation with
                {
                    Locale = locale,
                },
                (scope, _) =>
                {
                    spoken.Add(scope.Services.GetRequiredService<ICurrentLocale>().Locale);
                    return ValueTask.FromResult(Result.Success);
                },
                value => TriggerVerdict.Of(value),
                CancellationToken.None
            );
        }

        await Assert
            .That(spoken)
            .IsEquivalentTo(
                [Locale.Create("pt-BR").Value, Locale.Create(new LocalizationOptions().Default).Value],
                CollectionOrdering.Matching
            );
    }

    private static TriggerInvocation Traced(RecordedSpans spans, TriggerKind kind = TriggerKind.Endpoint) =>
        PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(kind: kind) with
        {
            TraceParent = spans.TraceParent,
        };

    private static async Task RunAsync(PipelineHarness harness, TriggerInvocation invocation, Func<Result> work) =>
        await harness.Pipeline.RunAsync(
            invocation,
            (_, _) => ValueTask.FromResult(work()),
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

    private static List<LogLevel> Logged(PipelineHarness harness) =>
        [
            .. harness
                .Logs.Entries.Where(entry => string.Equals(entry.Category, Category, StringComparison.Ordinal))
                .Select(entry => entry.Level),
        ];
}
