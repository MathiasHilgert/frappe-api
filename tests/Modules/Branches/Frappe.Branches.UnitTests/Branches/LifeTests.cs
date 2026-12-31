using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Branches.CloseBranch;
using Frappe.Branches.Application.Branches.LaunchBranch;
using Frappe.Branches.Application.Branches.SetLastDay;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Contracts.Data;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Branches;

/// <summary>How a branch lives: in preparation, in service, closed for good, and back.</summary>
public sealed class LifeTests
{
    private static readonly ClosingReasonCode Sold = new("sold");
    private static readonly Readiness Ready = new(
        HasStops: false,
        HasAddress: true,
        OpensSometime: true,
        HasContact: true,
        ServesSomehow: true
    );

    [Test]
    public async Task BranchThatLacksNothing_IsPutInService_AndTellsAllOfIt()
    {
        var branch = Palermo();

        Must(branch.Launch(Ready, Today, Now));

        await Assert
            .That((branch.Life.State, branch.LaunchedAt, branch.FirstLaunchedAt))
            .IsEqualTo((BranchState.InService, Now, Now));
        var told = branch.Events().OfType<BranchLaunched>().Single();
        await Assert
            .That((told.LaunchedAt, told.Branch.Name, told.Branch.State))
            .IsEqualTo((Now, branch.Name, BranchState.InService));
        await Assert.That(branch.Launch(Ready, Today, Now).Error).IsEqualTo(BranchErrors.InService);
    }

    [Test]
    public async Task BranchThatLacksSomething_IsNotPutInService_AndSaysAllOfIt()
    {
        var branch = Palermo();

        var refused = branch.Launch(Ready with { HasAddress = false, HasContact = false }, Today, Now);

        await Assert.That(refused.Error.Code).IsEqualTo(BranchErrors.NotReadyCode);
        await Assert.That(refused.Error.Message).Contains("address, contact");
        await Assert.That((branch.Life.State, branch.FirstLaunchedAt)).IsEqualTo((BranchState.InPreparation, null));
    }

    [Test]
    public async Task BranchThatNeverWorked_IsDeletedAndNotClosed()
    {
        await Assert.That(Palermo().Close(Sold, Today, Now).Error).IsEqualTo(BranchErrors.NotInService);
        await Assert.That(Palermo().SetLastDay(Today, Sold, Today, Now).Error).IsEqualTo(BranchErrors.NotInService);
        await Assert.That(Palermo().TakeBackLastDay(Today, Now).Error).IsEqualTo(BranchErrors.NotInService);
        await Assert.That(Palermo().Reopen(null, Now).Error).IsEqualTo(BranchErrors.NotClosed);
    }

    /// <summary>The last day that was chosen does not come any more: it closes now.</summary>
    [Test]
    public async Task BranchThatIsClosed_IsClosedAtOnce_WithItsReason_AndOnlyOnce()
    {
        var branch = InService();
        Must(branch.SetLastDay(Today.AddDays(9), new("end_of_lease"), Today, Now));

        Must(branch.Close(Sold, Today, Now));

        await Assert.That((branch.ClosedForGoodAt, branch.ClosingReason, branch.LastDay)).IsEqualTo((Now, Sold, null));
        await Assert
            .That(branch.Events().OfType<BranchClosed>().Single().Branch.State)
            .IsEqualTo(BranchState.ClosedForGood);
        await Assert.That(branch.Close(Sold, Today, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(branch.Launch(Ready, Today, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(branch.Delete(Now).Error).IsEqualTo(BranchErrors.WasInService);
    }

    [Test]
    [Arguments(-1, "branches.last_day.passed")]
    [Arguments(0, null)]
    [Arguments(731, null)]
    [Arguments(732, "branches.last_day.too_far")]
    public async Task LastDay_IsFromTodayOn_AndNotTooFar(int days, string? refused)
    {
        var result = InService().SetLastDay(Today.AddDays(days), Sold, Today, Now);

        await Assert.That(result.IsFailure ? result.Error.Code : null).IsEqualTo(refused);
    }

    /// <summary>
    /// It serves its last day whole. From the next one on it is closed, whether anybody wrote it down or not.
    /// </summary>
    [Test]
    public async Task LastDay_IsServedWhole_AndFinalOnceItPassed()
    {
        var branch = InService();
        Must(branch.SetLastDay(Today, Sold, Today, Now));
        Must(branch.SetLastDay(Today, Sold, Today, Now));

        await Assert.That(branch.Events().OfType<BranchLastDayChanged>()).Count().IsEqualTo(1);
        await Assert.That(branch.Life.StateOn(Today)).IsEqualTo(BranchState.InService);
        await Assert.That(branch.Life.StateOn(Today.AddDays(1))).IsEqualTo(BranchState.ClosedForGood);
        await Assert.That(branch.TakeBackLastDay(Today.AddDays(1), Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(branch.Close(Sold, Today.AddDays(1), Now).Error).IsEqualTo(BranchErrors.ClosedForGood);

        Must(branch.TakeBackLastDay(Today, Now));
        await Assert.That((branch.LastDay, branch.ClosingReason)).IsEqualTo((null, null));
        await Assert.That(branch.Life.StateOn(Today.AddDays(1))).IsEqualTo(BranchState.InService);
        Must(branch.TakeBackLastDay(Today, Now));
        await Assert.That(branch.Events().OfType<BranchLastDayChanged>()).Count().IsEqualTo(2);
    }

    /// <summary>
    /// It keeps what it had, and that it worked: it is never deleted, and may be closed again without starting.
    /// </summary>
    [Test]
    public async Task BranchThatIsReopened_IsInPreparationAgain_WithItsHistory()
    {
        var branch = InService();
        Must(branch.Close(Sold, Today, Now));

        Must(branch.Reopen(Name("Palermo Dos"), Now));

        await Assert
            .That((branch.Life.State, branch.Name.Value, branch.FoldedName))
            .IsEqualTo((BranchState.InPreparation, "Palermo Dos", "palermo dos"));
        await Assert
            .That((branch.ClosedForGoodAt, branch.ClosingReason, branch.FirstLaunchedAt))
            .IsEqualTo((null, null, Now));
        await Assert.That(branch.Delete(Now).Error).IsEqualTo(BranchErrors.WasInService);
        Must(branch.Close(Sold, Today, Now));
        await Assert.That(branch.Life.State).IsEqualTo(BranchState.ClosedForGood);
    }

    [Test]
    public async Task WhatChangesOfABranchThatWorks_IsTold_AndOfOneInPreparationIsNot()
    {
        var (preparing, working) = (Palermo(), InService());
        foreach (var branch in new[] { preparing, working })
        {
            Must(branch.Edit(new() { Name = Name("Otra") }, Today, Now));
            branch.HideAddress(Now);
            Must(branch.PublishAddress(Today, Now));
        }

        await Assert.That(preparing.Events().OfType<BranchChanged>()).IsEmpty();
        await Assert.That(working.Events().OfType<BranchChanged>()).Count().IsEqualTo(3);
    }

    /// <summary>
    /// Nobody wrote down yet that its last day ended, and it is closed all the same: only hiding it is left.
    /// </summary>
    [Test]
    public async Task BranchWhoseLastDayPassed_TakesNoChange_ButHidingItsAddress()
    {
        var branch = InService();
        Must(branch.SetLastDay(Today, Sold, Today, Now));
        var after = Today.AddDays(1);
        var somewhere = Address.Of(new("a", "1", null, null, null, null, null, AddressSource.ByHand));

        await Assert
            .That(branch.Edit(new() { Name = Name("Otra") }, after, Now).Error)
            .IsEqualTo(BranchErrors.ClosedForGood);
        await Assert
            .That(branch.Relocate(somewhere, branch.Locality, after, Now).Error)
            .IsEqualTo(BranchErrors.ClosedForGood);
        await Assert
            .That(branch.SetAddress(somewhere, branch.Locality, after, Now).Error)
            .IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(branch.PublishAddress(after, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(branch.Launch(Ready, after, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
        branch.HideAddress(Now);
        await Assert.That(branch.IsAddressPublic).IsFalse();
    }

    [Test]
    public async Task LastDayThatEnded_IsWrittenDownOnce_SinceItEnded()
    {
        var branch = InService();
        Must(branch.SetLastDay(Today, Sold, Today, Now));
        var ended = Now.AddHours(12);

        await Assert.That(branch.Settle(Today, ended)).IsFalse();
        await Assert.That(branch.Settle(Today.AddDays(1), ended)).IsTrue();
        await Assert.That(branch.Settle(Today.AddDays(1), ended)).IsFalse();

        await Assert
            .That((branch.ClosedForGoodAt, branch.LastDay, branch.ClosingReason))
            .IsEqualTo((ended, Today, Sold));
        await Assert.That(branch.Events().OfType<BranchClosed>().Single().ClosedAt).IsEqualTo(ended);
        await Assert.That(Palermo().Settle(Today, ended)).IsFalse();
    }

    /// <summary>
    /// Of one that was reopened and never started nobody heard, so nobody hears that it is closed again.
    /// </summary>
    [Test]
    public async Task ClosingABranchThatDidNotStartAgain_IsNotTold()
    {
        var branch = InService();
        Must(branch.Close(Sold, Today, Now));
        Must(branch.Reopen(null, Now));

        Must(branch.Close(Sold, Today, Now));

        await Assert.That(branch.Events().OfType<BranchClosed>()).Count().IsEqualTo(1);
    }

    [Test]
    public async Task AnotherReasonForTheSameLastDay_IsKept_AndNotTold()
    {
        var branch = InService();
        Must(branch.SetLastDay(Today, Sold, Today, Now));
        Must(branch.SetLastDay(Today, new("end_of_lease"), Today, Now));

        await Assert.That(branch.ClosingReason!.Value.Value).IsEqualTo("end_of_lease");
        await Assert.That(branch.Events().OfType<BranchLastDayChanged>()).Count().IsEqualTo(1);
    }

    [Test]
    public async Task EventsThatLeave_CarryPlainValues_AndTheWholeBranch()
    {
        var branch = InService();
        Must(branch.Edit(new() { Tags = [Tag("wifi")] }, Today, Now));
        Must(branch.SetLastDay(Today, Sold, Today, Now));
        Must(branch.Close(Sold, Today, Now));
        var facts = branch.Events().OfType<BranchClosed>().Single();

        var closed = new BranchClosedPublisher().Map(facts);

        await Assert.That((closed.BranchId, closed.ClosedAt)).IsEqualTo((branch.Id.Value, Now));
        await Assert
            .That((closed.Branch.State, closed.Branch.Type, closed.Branch.Locality))
            .IsEqualTo(("closed_for_good", "dining_room", "AR-02000010"));
        await Assert.That(string.Join(' ', closed.Branch.Offers)).IsEqualTo("eat_in pickup");
        await Assert.That(closed.Branch.Tags.Single()).IsEqualTo("wifi");
        await Assert
            .That(new BranchLaunchedPublisher().Map(new(branch.Id, Now, facts.Branch)).LaunchedAt)
            .IsEqualTo(Now);
        await Assert
            .That(new BranchChangedPublisher().Map(new(branch.Id, Now, facts.Branch)).Branch.Name)
            .IsEqualTo("Palermo");
        await Assert
            .That(
                new BranchLastDayChangedPublisher()
                    .Map(branch.Events().OfType<BranchLastDayChanged>().Single())
                    .Branch.LastDay
            )
            .IsEqualTo(Today);
    }

    [Test]
    public async Task ScheduleThatLeaves_SaysEachDay_AndWhatEachWayOfServingHas()
    {
        var hours = TimetableBuilder.HoursOf(
            TimetableBuilder.Day("09:00-13:00", "19:00-01:00"),
            delivery: DayHours.AllDay,
            deliveryLastOrder: 15
        );
        ScheduleFacts facts = new(
            [new(Today, TimetableBuilder.BuenosAires, new(5, 0))],
            hours,
            Next: null,
            [],
            [],
            [],
            []
        );

        var told = new ScheduleChangedPublisher().Map(new(BranchId.New(), Now, facts)).Schedule;

        await Assert
            .That(told.DayRules.Single())
            .IsEqualTo(new DayRuleData(Today, "America/Argentina/Buenos_Aires", new(5, 0)));
        await Assert.That(told.Hours!.Week.Select(day => day.Day).First()).IsEqualTo("monday");
        await Assert.That(told.Hours.Week[6].Shifts[1]).IsEqualTo(new ShiftData(new(19, 0), new(1, 0)));
        await Assert
            .That((told.Hours.Services.Single().Service, told.Hours.Services[0].LastOrderMinutes))
            .IsEqualTo(("delivery", 15));
        await Assert.That(told.Hours.Services[0].Week![0].IsAllDay).IsTrue();
        await Assert
            .That(
                new ScheduleChangedPublisher().Map(new(BranchId.New(), Now, facts with { Hours = null })).Schedule.Hours
            )
            .IsNull();
    }
}
