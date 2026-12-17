using Frappe.Platform.Domain;
using Frappe.Widgets.Application.Calibrations.CancelCalibration;
using Frappe.Widgets.Application.Calibrations.RevertCalibration;
using Frappe.Widgets.Application.Calibrations.RunCalibration;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Calibrations.Events;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Calibrations;

/// <summary>Every message against every state, as the receiver's state table says. A null state has no record yet.</summary>
public sealed class CalibrationStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly CalibrationId _id = CalibrationId.New();
    private readonly WidgetId _widget = WidgetId.New();
    private readonly FakeCalibrationRepository _calibrations = new();
    private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider _time = new(Now);

    [Test]
    [Arguments(null, false, nameof(CalibrationStatus.Running), "call")]
    [Arguments(null, true, nameof(CalibrationStatus.Expired), "nothing", nameof(CalibrationExpired))]
    [Arguments(nameof(CalibrationStatus.Running), false, nameof(CalibrationStatus.Running), "resume")]
    [Arguments(nameof(CalibrationStatus.Running), true, nameof(CalibrationStatus.Running), "resume")]
    [Arguments(nameof(CalibrationStatus.Completed), false, nameof(CalibrationStatus.Completed), "settled")]
    [Arguments(nameof(CalibrationStatus.Rejected), false, nameof(CalibrationStatus.Rejected), "settled")]
    [Arguments(nameof(CalibrationStatus.Cancelled), false, nameof(CalibrationStatus.Cancelled), "settled")]
    [Arguments(nameof(CalibrationStatus.Reverted), false, nameof(CalibrationStatus.Reverted), "settled")]
    [Arguments(nameof(CalibrationStatus.Expired), false, nameof(CalibrationStatus.Expired), "settled")]
    [Arguments(nameof(CalibrationStatus.Expired), true, nameof(CalibrationStatus.Expired), "settled")]
    public async Task Run(string? from, bool expired, string to, string answer, params string[] events)
    {
        Arrange(from);

        var result = await new StartCalibrationHandler(_calibrations, _time).Handle(
            new(_id, _widget, expired),
            CancellationToken.None
        );

        var got = result switch
        {
            { IsFailure: true } => result.Error.Code is CalibrationErrors.AlreadySettledCode ? "settled" : "error",
            { Value: null } => "nothing",
            { Value.Resume: true } => "resume",
            _ => "call",
        };
        await Assert.That(got).IsEqualTo(answer);
        await AssertAsync(to, events);
    }

    [Test]
    [Arguments(null, nameof(CalibrationStatus.Cancelled), false, nameof(CalibrationCancelled))]
    [Arguments(nameof(CalibrationStatus.Running), nameof(CalibrationStatus.Running), false)]
    [Arguments(
        nameof(CalibrationStatus.Completed),
        nameof(CalibrationStatus.Completed),
        false,
        nameof(CalibrationRevertRequested)
    )]
    [Arguments(nameof(CalibrationStatus.Rejected), nameof(CalibrationStatus.Rejected), true)]
    [Arguments(nameof(CalibrationStatus.Cancelled), nameof(CalibrationStatus.Cancelled), true)]
    [Arguments(nameof(CalibrationStatus.Reverted), nameof(CalibrationStatus.Reverted), true)]
    [Arguments(nameof(CalibrationStatus.Expired), nameof(CalibrationStatus.Expired), true)]
    public async Task Cancel(string? from, string to, bool settled, params string[] events)
    {
        Arrange(from);

        var result = await new CancelCalibrationHandler(_calibrations, _time).Handle(
            new(_id, _widget),
            CancellationToken.None
        );

        await Assert.That(result.IsFailure).IsEqualTo(settled);
        if (settled)
            await Assert.That(result.Error.Code).IsEqualTo(CalibrationErrors.AlreadySettledCode);

        await AssertAsync(to, events);
    }

    [Test]
    [Arguments(
        nameof(CalibrationOutcome.Completed),
        false,
        nameof(CalibrationStatus.Completed),
        nameof(CalibrationCompleted)
    )]
    [Arguments(
        nameof(CalibrationOutcome.Rejected),
        false,
        nameof(CalibrationStatus.Rejected),
        nameof(CalibrationRejected)
    )]
    [Arguments(
        nameof(CalibrationOutcome.Completed),
        true,
        nameof(CalibrationStatus.Completed),
        nameof(CalibrationCompleted),
        nameof(CalibrationRevertRequested)
    )]
    [Arguments(
        nameof(CalibrationOutcome.Rejected),
        true,
        nameof(CalibrationStatus.Rejected),
        nameof(CalibrationRejected)
    )]
    public async Task Outcome_AppliesTheCancellationThatArrivedMeanwhile(
        string outcome,
        bool cancelled,
        string to,
        params string[] events
    )
    {
        var calibration = Arrange(nameof(CalibrationStatus.Running))!;
        if (cancelled)
            Succeeds(calibration.Cancel(Now));

        var result = await new RecordCalibrationOutcomeHandler(_calibrations, _time).Handle(
            new(_id, Enum.Parse<CalibrationOutcome>(outcome)),
            CancellationToken.None
        );

        await Assert.That(result.IsSuccess).IsTrue();
        await AssertAsync(to, events);
    }

    [Test]
    [Arguments(null, CalibrationErrors.NotFoundCode)]
    [Arguments(nameof(CalibrationStatus.Running), CalibrationErrors.NotCompletedCode)]
    [Arguments(nameof(CalibrationStatus.Completed), null, nameof(CalibrationRevertRequested))]
    [Arguments(nameof(CalibrationStatus.Reverted), CalibrationErrors.NotCompletedCode)]
    public async Task ManualRevert_IsForCompletedOnes(string? from, string? error, params string[] events)
    {
        Arrange(from);

        var result = await new RequestRevertHandler(_calibrations, _time).Handle(new(_id), CancellationToken.None);

        await Assert.That(result.IsFailure ? result.Error.Code : null).IsEqualTo(error);
        if (from is { } state)
            await AssertAsync(state, events);
    }

    [Test]
    public async Task Revert_AsksBeforeItRepeats_AndSettlesOnce()
    {
        var calibration = Arrange(nameof(CalibrationStatus.Completed))!;
        var start = new StartRevertHandler(_calibrations);

        var first = await start.Handle(new(_id), CancellationToken.None);
        var second = await start.Handle(new(_id), CancellationToken.None);
        var recorded = calibration.RecordRevert(Now);
        var late = await start.Handle(new(_id), CancellationToken.None);

        await Assert.That(first.Value.Resume).IsFalse();
        await Assert.That(second.Value.Resume).IsTrue();
        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(late.Error.Code).IsEqualTo(CalibrationErrors.AlreadySettledCode);
        await AssertAsync(nameof(CalibrationStatus.Reverted), [nameof(CalibrationReverted)]);
    }

    private static void Succeeds(Result arranged)
    {
        if (arranged.IsFailure)
            throw new InvalidOperationException(arranged.Error.Code);
    }

    private Calibration? Arrange(string? from)
    {
        if (from is null)
            return null;

        var status = Enum.Parse<CalibrationStatus>(from);
        var calibration = status switch
        {
            CalibrationStatus.Expired => Calibration.Expire(_id, _widget, Now),
            CalibrationStatus.Cancelled => Calibration.CancelBeforeStart(_id, _widget, Now),
            _ => Calibration.Start(_id, _widget),
        };
        if (status is CalibrationStatus.Completed or CalibrationStatus.Reverted)
            Succeeds(calibration.RecordOutcome(CalibrationOutcome.Completed, Now));

        if (status is CalibrationStatus.Rejected)
            Succeeds(calibration.RecordOutcome(CalibrationOutcome.Rejected, Now));

        if (status is CalibrationStatus.Reverted)
            Succeeds(calibration.RecordRevert(Now));

        ((IAggregateRoot)calibration).ClearDomainEvents();
        _calibrations.Add(calibration);
        return calibration;
    }

    private async Task AssertAsync(string status, string[] events)
    {
        var calibration = (await _calibrations.GetAsync(_id, CancellationToken.None))!;
        await Assert.That(calibration.Status.ToString()).IsEqualTo(status);
        await Assert
            .That(calibration.DomainEvents.Select(raised => raised.GetType().Name))
            .IsEquivalentTo(events, CollectionOrdering.Matching);
    }
}
