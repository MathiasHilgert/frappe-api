using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Holidays.Events;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Holidays;

/// <summary>What a business is asked of a holiday, and what it answers. The day is 1 May 2027.</summary>
public sealed class HolidayQuestionTests
{
    private static readonly DateTimeOffset Now = At("2027-04-16 09:00");

    private static readonly Holiday LabourDay = new("AR", "labour-day", Date("2027-05-01"));

    private readonly BranchId _palermo = BranchId.New();
    private readonly BranchId _centro = BranchId.New();

    /// <summary>
    /// One request for the business, that names its branches, and one reminder for the ones that did not answer.
    /// </summary>
    [Test]
    public async Task Business_IsAskedOnce_AndRemindedOnce_OfWhatIsLeft()
    {
        var question = HolidayQuestion.Of(LabourDay);

        question.Ask([_palermo, _centro], Date("2027-04-16"), Now);
        question.Ask([_palermo, _centro], Date("2027-04-17"), Now);
        question.Answer(_palermo, HolidayAnswer.AsUsual, isInService: true, Now);
        question.Ask([_palermo, _centro], Date("2027-04-27"), Now);
        question.Ask([_palermo, _centro], Date("2027-04-28"), Now);
        question.Ask([_palermo, _centro], Date("2027-04-29"), Now);

        await Assert.That(Told(question)).IsEqualTo("asked 2, AsUsual, reminded 1");
        await Assert.That(question.Events().OfType<HolidayReminded>().Single().Branches.Single()).IsEqualTo(_centro);
    }

    /// <summary>
    /// One that is there since now is asked for alone, once, and it reminds nobody: the others keep their reminder.
    /// </summary>
    [Test]
    public async Task BranchThatIsThereSinceNow_IsAskedForAlone()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo], Date("2027-04-16"), Now);

        question.AskAlso(_centro, Date("2027-04-29"), Now);
        question.AskAlso(_centro, Date("2027-04-29"), Now);
        question.AskAlso(_palermo, Date("2027-04-29"), Now);

        await Assert.That(Told(question)).IsEqualTo("asked 1, asked 1");
        await Assert.That(question.Events().OfType<HolidayAsked>().Last().Branches.Single()).IsEqualTo(_centro);
        question.Ask([_palermo, _centro], Date("2027-04-29"), Now);
        await Assert.That(question.Events().OfType<HolidayReminded>().Single().Branches.Single()).IsEqualTo(_palermo);
    }

    /// <summary>
    /// It went where the holiday is not kept: nobody waits for it, and what it closed stays answered.
    /// </summary>
    [Test]
    [Arguments(null, null, 0)]
    [Arguments(nameof(HolidayAnswer.AsUsual), null, 1)]
    [Arguments(nameof(HolidayAnswer.Closed), nameof(HolidayAnswer.Closed), 0)]
    public async Task BranchThatWentElsewhere_IsNotWaitedFor(string? said, string? left, int told)
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo], Date("2027-04-16"), Now);
        if (said is not null)
            question.Answer(_palermo, Enum.Parse<HolidayAnswer>(said), isInService: true, Now);

        question.IsNotOf(_palermo, isInService: true, Now);

        await Assert.That(question.AnswerOf(_palermo)?.ToString()).IsEqualTo(left);
        await Assert.That(question.Replies.Count).IsEqualTo(left is null ? 0 : 1);
        await Assert.That(question.Events().OfType<HolidayUnanswered>()).Count().IsEqualTo(told);
    }

    /// <summary>
    /// Telling it when its branch is put in service is no new answer, so it is not counted. It is told of a holiday
    /// that moved too, as whoever heard it then still has it.
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AnswerOfABranchThatIsPutInService_IsTold_AndNotCountedAgain(bool isGone)
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Answer(_palermo, HolidayAnswer.AsUsual, isInService: false, Now);
        if (isGone)
            question.IsNoLonger(movedTo: null);

        question.TellAnswerOf(_palermo, Now);
        question.TellAnswerOf(_centro, Now);

        var told = question.Events().OfType<HolidayAnswerTold>().Single();
        await Assert.That((told.BranchId, told.Answer)).IsEqualTo((_palermo, HolidayAnswer.AsUsual));
        await Assert.That(question.Events().OfType<HolidayAnswered>()).IsEmpty();
    }

    /// <summary>
    /// Others heard the answer, so they hear that it counts no more. Of a branch that does not work they heard none.
    /// </summary>
    [Test]
    public async Task AnswerThatCountsNoMore_IsTold_WhenItWasTold()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo, _centro], Date("2027-04-16"), Now);
        question.Answer(_palermo, HolidayAnswer.AsUsual, isInService: true, Now);

        question.CountsNoMore(_palermo, isInService: true, Now);
        question.CountsNoMore(_palermo, isInService: true, Now);
        question.CountsNoMore(_centro, isInService: true, Now);
        question.Answer(_centro, HolidayAnswer.Closed, isInService: false, Now);
        question.CountsNoMore(_centro, isInService: false, Now);

        var told = question.Events().OfType<HolidayUnanswered>().Single();
        await Assert.That((told.Holiday, told.BranchId)).IsEqualTo((LabourDay, _palermo));
        await Assert.That(question.Replies).IsEmpty();
    }

    [Test]
    public async Task Nobody_IsReminded_WhenEveryBranchAnswered_OrNeedsNoAnswerAnyMore()
    {
        var answered = HolidayQuestion.Of(LabourDay);
        answered.Ask([_palermo], Date("2027-04-16"), Now);
        answered.Answer(_palermo, HolidayAnswer.Closed, isInService: true, Now);
        answered.Ask([_palermo], Date("2027-04-28"), Now);

        var loadedByHand = HolidayQuestion.Of(LabourDay);
        loadedByHand.Ask([_palermo], Date("2027-04-16"), Now);
        loadedByHand.Ask([], Date("2027-04-28"), Now);

        await Assert.That(Told(answered)).IsEqualTo("asked 1, Closed");
        await Assert.That(answered.Replies.Single().AskedOn).IsEqualTo(Date("2027-04-16"));
        await Assert.That(Told(loadedByHand)).IsEqualTo("asked 1");
    }

    /// <summary>Whoever is asked when there is no time left is not told the same thing twice in a row.</summary>
    [Test]
    [Arguments("2027-04-27", "asked 1, reminded 1")]
    [Arguments("2027-04-28", "asked 1")]
    [Arguments("2027-04-30", "asked 1")]
    public async Task HolidayThatIsAskedLate_HasNoReminder(string asked, string expected)
    {
        var question = HolidayQuestion.Of(LabourDay);

        for (var day = Date(asked); day <= LabourDay.Day; day = day.AddDays(1))
            question.Ask([_palermo], day, Now);

        await Assert.That(Told(question)).IsEqualTo(expected);
    }

    /// <summary>One that was put in service after the rest were asked is asked alone.</summary>
    [Test]
    public async Task BranchThatBeganLater_IsAskedAlone()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo], Date("2027-04-16"), Now);

        question.Ask([_palermo, _centro], Date("2027-04-20"), Now);

        await Assert.That(Told(question)).IsEqualTo("asked 1, asked 1");
        await Assert.That(question.Events().OfType<HolidayAsked>().Last().Branches.Single()).IsEqualTo(_centro);
    }

    /// <summary>The rest were asked in time and are reminded. It was asked yesterday.</summary>
    [Test]
    public async Task BranchThatIsAskedLate_IsNotReminded_ThoughAnotherIs()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo], Date("2027-04-16"), Now);

        question.Ask([_palermo, _centro], Date("2027-04-28"), Now);
        question.Ask([_palermo, _centro], Date("2027-04-29"), Now);

        var alone = HolidayQuestion.Of(LabourDay);
        alone.Ask([_palermo], Date("2027-04-16"), Now);
        alone.Answer(_palermo, HolidayAnswer.Closed, isInService: true, Now);
        alone.Ask([_centro], Date("2027-04-29"), Now);
        alone.Ask([_centro], Date("2027-04-30"), Now);

        await Assert.That(Told(question)).IsEqualTo("asked 1, reminded 1, asked 1");
        await Assert.That(question.Events().OfType<HolidayReminded>().Single().Branches.Single()).IsEqualTo(_palermo);
        await Assert.That(Told(alone)).IsEqualTo("asked 1, Closed, asked 1");
    }

    /// <summary>Its day was changed by hand: it is as one that never answered.</summary>
    [Test]
    public async Task BranchWhoseAnswerIsForgotten_IsAskedAgain()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo, _centro], Date("2027-04-16"), Now);
        question.Answer(_palermo, HolidayAnswer.Closed, isInService: true, Now);

        question.CountsNoMore(_palermo, isInService: false, Now);
        var after = question.AnswerOf(_palermo);
        question.Ask([_palermo, _centro], Date("2027-04-17"), Now);

        await Assert.That(after).IsNull();
        await Assert.That(Told(question)).IsEqualTo("asked 2, Closed, asked 1");
    }

    [Test]
    public async Task BranchThatAnsweredBefore_IsNotAsked()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Answer(_palermo, HolidayAnswer.OtherHours, isInService: true, Now);

        question.Ask([_palermo], Date("2027-04-16"), Now);

        await Assert.That(Told(question)).IsEqualTo("OtherHours");
        await Assert.That(question.AnswerOf(_palermo)).IsEqualTo(HolidayAnswer.OtherHours);
        await Assert.That(question.AnswerOf(_centro)).IsNull();
    }

    /// <summary>Another answer takes its place, and the same one again is no news.</summary>
    [Test]
    public async Task Answer_IsTheLastOne()
    {
        var question = HolidayQuestion.Of(LabourDay);

        question.Answer(_palermo, HolidayAnswer.Closed, isInService: true, Now);
        question.Answer(_palermo, HolidayAnswer.Closed, isInService: true, Now);
        question.Answer(_palermo, HolidayAnswer.AsUsual, isInService: true, Now);
        question.Answer(_centro, HolidayAnswer.Closed, isInService: false, Now);

        await Assert.That(Told(question)).IsEqualTo("Closed, AsUsual");
        await Assert.That(question.AnswerOf(_palermo)).IsEqualTo(HolidayAnswer.AsUsual);
        await Assert.That(question.AnswerOf(_centro)).IsEqualTo(HolidayAnswer.Closed);
    }

    /// <summary>The new day is another question: of this one nobody is asked any more.</summary>
    [Test]
    public async Task HolidayThatMoved_IsAskedNoMore()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo], Date("2027-04-16"), Now);

        var isNews = question.IsNoLonger(Date("2027-05-03"));
        var again = question.IsNoLonger(Date("2027-05-03"));
        question.Ask([_palermo], Date("2027-04-28"), Now);

        await Assert.That((isNews, again)).IsEqualTo((true, false));
        await Assert.That((question.IsGone, question.MovedTo)).IsEqualTo((true, Date("2027-05-03")));
        await Assert.That(Told(question)).IsEqualTo("asked 1");
    }

    /// <summary>A decree moved it and another one took that back: it is asked as before.</summary>
    [Test]
    public async Task HolidayThatCameBack_IsAskedAgain()
    {
        var question = HolidayQuestion.Of(LabourDay);
        question.Ask([_palermo], Date("2027-04-16"), Now);
        question.IsNoLonger(Date("2027-05-03"));

        var isNews = question.IsBack();
        var again = question.IsBack();
        question.Ask([_palermo], Date("2027-04-28"), Now);

        await Assert.That((isNews, again)).IsEqualTo((true, false));
        await Assert.That((question.IsGone, question.MovedTo)).IsEqualTo((false, null));
        await Assert.That(Told(question)).IsEqualTo("asked 1, reminded 1");
    }

    private static string Told(HolidayQuestion question) =>
        string.Join(
            ", ",
            question
                .Events()
                .Select(one =>
                    one switch
                    {
                        HolidayAsked asked => $"asked {asked.Branches.Count}",
                        HolidayReminded reminded => $"reminded {reminded.Branches.Count}",
                        HolidayAnswered answered => $"{answered.Answer}",
                        _ => "?",
                    }
                )
        );
}
