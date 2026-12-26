using Frappe.Translations.Domain.Requests;
using Frappe.Translations.Domain.Requests.Events;
using Frappe.Translations.UnitTests.Texts;

namespace Frappe.Translations.UnitTests.Requests;

public sealed class TranslationRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly Locale English = TextFixtures.English;
    private static readonly Locale German = TextFixtures.German;
    private static readonly RequestSubject Subject = RequestSubject.Create("samples.sample.name:7").Value;
    private static readonly RequestTimes Times = TextFixtures.Settings.Times;

    [Test]
    public async Task Request_WaitsForAMinuteWithNoChange_AndLivesADayMore()
    {
        var request = Queue(revision: 1, English);
        var later = Now.AddSeconds(35);

        var isReplaced = request.Replace(Ask(revision: 2, "Budín", English), Times, later);

        await Assert.That(isReplaced).IsTrue();
        await Assert.That(request.DueAt).IsEqualTo(later.AddMinutes(1));
        await Assert.That(request.GivesUpAt).IsEqualTo(later.AddMinutes(1).AddDays(1));
        await Assert.That(request.Batch.Texts.Single().Text.Value).IsEqualTo("Budín");
        await Assert.That(request.Subject).IsEqualTo(Subject);
    }

    [Test]
    [Arguments(5)]
    [Arguments(4)]
    public async Task OldOrRepeatedRequest_TakesNoPlace_AndMovesNoTime(long revision)
    {
        var request = Queue(revision: 5, English);

        var isReplaced = request.Replace(Ask(revision, "Budín", German), Times, Now.AddSeconds(35));

        await Assert.That(isReplaced).IsFalse();
        await Assert.That(request.DueAt).IsEqualTo(Now.AddMinutes(1));
        await Assert.That(request.Batch.Texts.Single().Text.Value).IsEqualTo("Flan");
        await Assert.That(request.Languages.Single().Language).IsEqualTo(English);
    }

    [Test]
    public async Task NewerRequest_WaitsForItsOwnLanguages_FromTheStart()
    {
        var request = Queue(revision: 1, English, German);
        var kept = request.Languages.Single(one => one.Language == German);
        request.Take(Times, Now);
        request.AskAgain(null, Now.AddHours(1));

        request.Replace(Ask(revision: 2, "Budín", German, TextFixtures.Tag("fr"), German), Times, Now.AddHours(2));

        await Assert.That(request.Languages.Select(one => one.Language.Value)).IsEquivalentTo(["de", "fr"]);
        await Assert.That(request.Languages.Select(one => one.TakenUntil)).ContainsOnly(one => one is null);
        // The same row: another one with its key would be written next to it.
        await Assert.That(request.Languages.Contains(kept)).IsTrue();
        await Assert.That(request.Attempts).IsEqualTo(0);
    }

    [Test]
    public async Task Language_IsOfWhoTookIt_UntilItsTimeEnds()
    {
        var request = Queue(revision: 1, English, German);

        var first = request.Take(Times, Now);
        var meanwhile = request.Take(Times, Now + Times.Lease - TimeSpan.FromSeconds(1));
        var after = request.Take(Times, Now + Times.Lease);

        await Assert.That(first).IsEquivalentTo([English, German]);
        await Assert.That(meanwhile).IsEmpty();
        await Assert.That(after).IsEquivalentTo([English, German]);
    }

    [Test]
    public async Task Language_IsToldOnce_AndTheLastOneSettlesTheRequest()
    {
        var request = Queue(revision: 1, English, German);

        request.Tell(English, new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = "Custard" });
        request.Tell(English, new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = "Another" });
        var isSettled = request.IsSettled;
        request.GiveUp(German, FailureReason.Rejected);
        request.GiveUp(German, FailureReason.Rejected);

        var told = (TextsTranslated)request.DomainEvents[0];
        await Assert.That(isSettled).IsFalse();
        await Assert.That(request.IsSettled).IsTrue();
        await Assert.That(request.DomainEvents.Count).IsEqualTo(2);
        await Assert.That(told.Texts.Single().Translation).IsEqualTo("Custard");
        await Assert.That(told.Source).IsEqualTo(TextFixtures.Spanish);
        await Assert
            .That(request.DomainEvents[1])
            .IsEqualTo(new LanguageGivenUp(request.AskedAs, Subject, German, FailureReason.Rejected));
    }

    [Test]
    public async Task LanguageNobodyAnswered_IsAskedAgain_LaterEachTime()
    {
        var request = Queue(revision: 1, English);
        List<double> waits = [];
        for (var attempt = 1; attempt <= 6; attempt++)
        {
            request.Take(Times, Now);
            request.Release(English);
            waits.Add((request.AskAgain(null, Now)!.Value - Now).TotalMinutes);
        }

        double[] least = [1, 5, 15, 30, 60, 60];
        foreach (var (wait, minutes) in waits.Zip(least))
            await Assert.That(wait).IsBetween(minutes, minutes * 1.2);

        await Assert.That(request.Attempts).IsEqualTo(6);
        await Assert.That(request.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task ProviderThatSaysHowLong_IsGivenThat_ButNeverPastTheEnd()
    {
        var request = Queue(revision: 1, English);

        var longer = request.AskAgain(TimeSpan.FromHours(3), Now);
        var shorter = request.AskAgain(TimeSpan.FromSeconds(1), Now);
        var past = request.AskAgain(TimeSpan.FromDays(9), Now);

        await Assert.That(longer).IsEqualTo(Now.AddHours(3));
        await Assert.That(shorter!.Value).IsGreaterThanOrEqualTo(Now.AddMinutes(5));
        await Assert.That(past).IsEqualTo(request.GivesUpAt);
        await Assert.That(request.DueAt).IsEqualTo(request.GivesUpAt);
    }

    [Test]
    public async Task WaitingForRoom_IsNoFailedTry_AndIsNeverLong()
    {
        var request = Queue(revision: 1, English);
        var room = TimeSpan.FromSeconds(12);
        for (var turn = 0; turn < 20; turn++)
        {
            request.Take(Times, Now);
            request.Release(English);
            var wait = request.WaitForRoom(room, Now)!.Value - Now;
            await Assert.That(wait).IsBetween(room, room + TimeSpan.FromSeconds(30));
        }

        await Assert.That(request.Attempts).IsEqualTo(0);
        await Assert.That(request.WaitForRoom(room, request.GivesUpAt)).IsNull();
        await Assert.That(request.IsSettled).IsTrue();
    }

    [Test]
    public async Task WhenItsTimeEnds_EveryLanguageLeftIsGivenUp()
    {
        var request = Queue(revision: 1, English, German);

        var next = request.AskAgain(null, request.GivesUpAt);

        await Assert.That(next).IsNull();
        await Assert.That(request.IsSettled).IsTrue();
        await Assert
            .That(request.DomainEvents.Cast<LanguageGivenUp>().Select(one => (one.Language, one.Reason)))
            .IsEquivalentTo([(English, FailureReason.Unavailable), (German, FailureReason.Unavailable)]);
    }

    [Test]
    public async Task WhatAnotherWorkerHas_IsLookedAtWhenItsTimeEnds_AndIsNoFailedTry()
    {
        var request = Queue(revision: 1, English);
        request.Take(Times, Now);

        var next = request.AskAgain(null, Now.AddSeconds(10));

        await Assert.That(next).IsEqualTo(Now + Times.Lease);
        await Assert.That(request.Attempts).IsEqualTo(0);
    }

    [Test]
    public async Task Settled_HasNothingToAskAgain()
    {
        var request = Queue(revision: 1, English);
        request.GiveUp(English, FailureReason.Rejected);

        await Assert.That(request.AskAgain(null, Now)).IsNull();
    }

    [Test]
    [Arguments(null)]
    [Arguments(" ")]
    public async Task Subject_ThatSaysNothing_IsRefused(string? subject) =>
        await Assert.That(RequestSubject.Create(subject).Error.Code).IsEqualTo(RequestSubject.InvalidCode);

    [Test]
    [Arguments("widgets.widget.description:7", "widgets")]
    [Arguments("widgets", "unknown")]
    [Arguments(".widget", "unknown")]
    public async Task Subject_StartsWithTheModuleThatAsks(string subject, string module) =>
        await Assert.That(RequestSubject.Create(subject).Value.Asker.Value).IsEqualTo(module);

    [Test]
    public async Task Subject_HasALimit()
    {
        var longest = new string('x', RequestSubject.MaxLength);

        await Assert.That(RequestSubject.Create(longest).IsSuccess).IsTrue();
        await Assert.That(RequestSubject.Create(longest + "x").IsFailure).IsTrue();
    }

    private static Asked Ask(long revision, string text, params Locale[] languages) =>
        new(new(Guid.CreateVersion7()), new(revision), TextFixtures.Batch(TextFixtures.Text("name", text)), languages);

    private static TranslationRequest Queue(long revision, params Locale[] languages) =>
        TranslationRequest.Queue(Subject, Ask(revision, "Flan", languages), Times, Now);
}
