using Frappe.Identity.Domain.Codes;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.UnitTests.Codes;

public sealed class EmailCodeTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Code_IsGoodForFifteenMinutes_AndNotAMomentMore()
    {
        var code = EmailCode.First(Noon);

        await Assert.That(code.CountTry(Guid.NewGuid(), Noon.AddMinutes(15).AddTicks(-1)).IsSuccess).IsTrue();
        await Assert
            .That(code.CountTry(Guid.NewGuid(), Noon.AddMinutes(15)).Error.Code)
            .IsEqualTo(CodeErrors.ExpiredCode);
        await Assert.That(code.Tries.Count).IsEqualTo(1);
    }

    [Test]
    public async Task SixthTry_IsRefused_EvenWithTheRightCode()
    {
        var code = Tried(5);

        await Assert.That(code.CountTry(Guid.NewGuid(), Noon).Error.Code).IsEqualTo(CodeErrors.SpentCode);
        await Assert.That(code.Tries.Count).IsEqualTo(5);
    }

    [Test]
    public async Task SameTry_IsCountedOnce_AndGoesOnThoughItWasTheLast()
    {
        var code = Tried(4);
        var last = Guid.NewGuid();

        var first = code.CountTry(last, Noon);
        var again = code.CountTry(last, Noon.AddMinutes(15));

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(code.Tries.Count).IsEqualTo(5);
        await Assert.That(code.CountTry(Guid.NewGuid(), Noon).Error.Code).IsEqualTo(CodeErrors.SpentCode);
    }

    [Test]
    [Arguments(4, 14, true)]
    [Arguments(5, 14, false)]
    [Arguments(0, 15, false)]
    public async Task Code_IsGood_WhileItHasATryLeftAndTime(int tries, int minutes, bool good) =>
        await Assert.That(Tried(tries).IsGood(Noon.AddMinutes(minutes))).IsEqualTo(good);

    [Test]
    public async Task AskingAgain_SendsTheSameCode_GoodForAnotherFifteenMinutes_WithTheTriesItHadLeft()
    {
        var code = Tried(4);

        var sent = code.SendAgain(Noon.AddMinutes(10));

        await Assert.That(sent.IsSuccess).IsTrue();
        await Assert.That(code.Number).IsEqualTo(1);
        await Assert.That(code.Tries.Count).IsEqualTo(4);
        await Assert.That(code.ExpiresAt).IsEqualTo(Noon.AddMinutes(25));
        await Assert.That(code.NextAt).IsEqualTo(Noon.AddMinutes(11));
    }

    [Test]
    [Arguments(0, 15)]
    [Arguments(5, 1)]
    public async Task CodeThatIsNoLongerGood_IsReplaced_WithAllItsTries(int tries, int minutes)
    {
        var code = Tried(tries);

        var sent = code.SendAgain(Noon.AddMinutes(minutes));

        await Assert.That(sent.IsSuccess).IsTrue();
        await Assert.That(code.Number).IsEqualTo(2);
        await Assert.That(code.Tries.Count).IsEqualTo(0);
    }

    [Test]
    public async Task AskingWithinTheMinute_SaysHowLongToWait_AndSendsNothing()
    {
        var code = EmailCode.First(Noon);

        var sent = code.SendAgain(Noon.AddSeconds(45));

        await Assert.That(sent.Error.Kind).IsEqualTo(ErrorKind.TooSoon);
        await Assert.That(sent.Error.RetryAfter).IsEqualTo(TimeSpan.FromSeconds(15));
        await Assert.That(code.SentAt).IsEqualTo(Noon);
    }

    [Test]
    [Arguments("000000", true)]
    [Arguments("482913", true)]
    [Arguments("48291", false)]
    [Arguments("4829130", false)]
    [Arguments("48291a", false)]
    [Arguments("٤٨٢٩١٣", false)]
    [Arguments(null, false)]
    public async Task TypedCode_IsSixDigits(string? typed, bool valid) =>
        await Assert.That(OneTimeCode.Create(typed).IsSuccess).IsEqualTo(valid);

    private static EmailCode Tried(int times)
    {
        var code = EmailCode.First(Noon);
        var counted = Enumerable
            .Range(0, times)
            .Select(_ => code.CountTry(Guid.NewGuid(), Noon))
            .Count(one => one.IsSuccess);
        return counted == times ? code : throw new InvalidOperationException("A try was refused.");
    }
}
