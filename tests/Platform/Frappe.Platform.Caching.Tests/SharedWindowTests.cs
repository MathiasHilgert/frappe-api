using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Frappe.Platform.Caching.Tests;

/// <summary>A window is one for every replica, slides, and says how long is really left.</summary>
[ClassDataSource<Valkey>(Shared = SharedType.PerClass)]
public sealed class SharedWindowTests(Valkey valkey)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task TwoReplicas_ReachTheLimitTogether()
    {
        Clock clock = new(Noon);
        await using var one = Replica(clock);
        await using var other = Replica(clock);
        var window = Window(limit: 3);

        var first = await TakeAsync(one, window);
        var second = await TakeAsync(other, window);
        var third = await TakeAsync(one, window);
        var fourth = await TakeAsync(other, window);
        var fifth = await TakeAsync(one, window);

        await Assert.That(first!.Value.IsTaken && second!.Value.IsTaken && third!.Value.IsTaken).IsTrue();
        await Assert.That(fourth!.Value.IsTaken).IsFalse();
        await Assert.That(fifth!.Value.IsTaken).IsFalse();
    }

    [Test]
    public async Task EachName_HasItsOwnWindow()
    {
        await using var replica = Replica(new Clock(Noon));
        var window = Window(limit: 1);

        await TakeAsync(replica, window);
        var again = await TakeAsync(replica, window);
        var another = await TakeAsync(replica, window with { Name = Name() });

        await Assert.That(again!.Value.IsTaken).IsFalse();
        await Assert.That(another!.Value.IsTaken).IsTrue();
    }

    [Test]
    public async Task Wait_SaysHowLong_AndTakesNothing()
    {
        await using var replica = Replica(new Clock(Noon));
        var windows = replica.GetRequiredService<ISharedWindows>();
        var window = Window(limit: 1);

        var free = await windows.WaitAsync(window.Name, [window.Window], CancellationToken.None);
        var taken = await TakeAsync(replica, window);
        var wait = await windows.WaitAsync(window.Name, [window.Window], CancellationToken.None);
        var refused = await TakeAsync(replica, window);

        await Assert.That(free).IsNull();
        await Assert.That(taken!.Value.IsTaken).IsTrue();
        await Assert.That(wait).IsEqualTo(refused!.Value.RetryAfter);
    }

    [Test]
    public async Task WindowThatIsForgotten_StartsAgain_AndTheOthersDoNot()
    {
        await using var replica = Replica(new Clock(Noon));
        var (window, other) = (Window(limit: 1), Window(limit: 1) with { Name = Name() });
        await TakeAsync(replica, window);
        await TakeAsync(replica, other);

        await replica
            .GetRequiredService<ISharedWindows>()
            .ForgetAsync(window.Name, [window.Window], CancellationToken.None);

        await Assert.That((await TakeAsync(replica, window))!.Value.IsTaken).IsTrue();
        await Assert.That((await TakeAsync(replica, other))!.Value.IsTaken).IsFalse();
    }

    [Test]
    [Arguments(true, false)]
    [Arguments(false, true)]
    public async Task WindowThatSlides_LetsNoBurstThroughAtItsEdge(bool slides, bool isTakenAfterTheEdge)
    {
        Clock clock = new(Noon.AddSeconds(59));
        await using var replica = Replica(clock);
        var window = new Asked(Name(), new SharedWindow(4, Minute, slides));
        for (var taken = 0; taken < 4; taken++)
            await Assert.That((await TakeAsync(replica, window))!.Value.IsTaken).IsTrue();

        // Two seconds later the clock is in the next window, and the last minute still holds the four.
        clock.Advance(TimeSpan.FromSeconds(2));
        var afterTheEdge = await TakeAsync(replica, window);

        await Assert.That(afterTheEdge!.Value.IsTaken).IsEqualTo(isTakenAfterTheEdge);
    }

    [Test]
    public async Task WindowThatSlides_LetsNoMoreThanItsLimitThrough_InAnyMinute()
    {
        // A burst at the very end of a minute of the clock, and then somebody who never stops asking.
        Clock clock = new(Noon.AddSeconds(59.9));
        await using var replica = Replica(clock);
        var window = Window(limit: 30);
        List<DateTimeOffset> taken = [];
        for (var burst = 0; burst < 30; burst++)
            await AskAsync();

        for (var asked = 0; asked < 1300; asked++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(100));
            await AskAsync();
        }

        var most = taken.Max(start => taken.Count(at => at >= start && at < start + Minute));
        await Assert.That(most).IsEqualTo(30);
        await Assert.That(taken.Count).IsGreaterThan(60);

        async Task AskAsync()
        {
            if ((await TakeAsync(replica, window))!.Value.IsTaken)
                taken.Add(clock.GetUtcNow());
        }
    }

    [Test]
    [Arguments(0, 10)]
    [Arguments(20, 10)]
    [Arguments(45, 2)]
    public async Task Refusal_SaysHowLongIsReallyLeft(int secondsIntoTheWindow, int limit)
    {
        Clock clock = new(Noon.AddSeconds(secondsIntoTheWindow));
        await using var replica = Replica(clock);
        var window = Window(limit);
        for (var taken = 0; taken < limit; taken++)
            await TakeAsync(replica, window);

        var refused = (await TakeAsync(replica, window))!.Value;
        clock.Advance(refused.RetryAfter / 2);
        var tooSoon = (await TakeAsync(replica, window))!.Value;
        clock.Advance(tooSoon.RetryAfter);
        var onTime = (await TakeAsync(replica, window))!.Value;

        await Assert.That(refused.IsTaken).IsFalse();
        await Assert.That(tooSoon.IsTaken).IsFalse();
        await Assert.That(onTime.IsTaken).IsTrue();

        // All were taken at once, so the wait is the whole minute and the second it is counted by.
        await Assert.That(refused.RetryAfter).IsEqualTo(Minute + TimeSpan.FromSeconds(1));
        await Assert.That(tooSoon.RetryAfter).IsLessThanOrEqualTo(refused.RetryAfter - (refused.RetryAfter / 2));
    }

    [Test]
    public async Task WindowThatDoesNotSlide_StartsAgainWithTheCalendar()
    {
        Clock clock = new(Noon.AddHours(5));
        await using var replica = Replica(clock);
        var day = new Asked(Name(), new SharedWindow(Limit: 1, TimeSpan.FromDays(1), Slides: false));

        await TakeAsync(replica, day);
        var refused = (await TakeAsync(replica, day))!.Value;
        clock.Advance(refused.RetryAfter);
        var tomorrow = (await TakeAsync(replica, day))!.Value;

        await Assert.That(refused.IsTaken).IsFalse();
        await Assert.That(refused.RetryAfter).IsEqualTo(TimeSpan.FromHours(7));
        await Assert.That(tomorrow.IsTaken).IsTrue();
    }

    [Test]
    public async Task Name_IsNeverKeptAsItIsWritten()
    {
        await using var replica = Replica(new Clock(Noon));
        var name = $"address:203.0.113.9:{Guid.NewGuid():N}";

        await TakeAsync(replica, new Asked(name, new SharedWindow(Limit: 5, Minute, Slides: true)));

        await using var connection = await ConnectionMultiplexer.ConnectAsync(valkey.ConnectionString);
        var server = connection.GetServer(connection.GetEndPoints()[0]);
        List<string> keys = [];
        await foreach (var key in server.KeysAsync(pattern: "frappe:windows:*"))
            keys.Add(key.ToString());

        await Assert.That(keys).IsNotEmpty();
        await Assert.That(keys.Exists(key => key.Contains("203.0.113.9", StringComparison.Ordinal))).IsFalse();
    }

    [Test]
    public async Task WindowsOfOneName_AreTakenTogether_OrNotAtAll()
    {
        Clock clock = new(Noon);
        await using var replica = Replica(clock);
        var windows = replica.GetRequiredService<ISharedWindows>();
        SharedWindow minute = new(Limit: 2, Minute, Slides: true);
        SharedWindow day = new(Limit: 1, TimeSpan.FromDays(1), Slides: false);
        var name = Name();

        var both = (await windows.TakeAsync(name, [minute, day], CancellationToken.None))!.Value;
        var refused = (await windows.TakeAsync(name, [minute, day], CancellationToken.None))!.Value;
        var minuteAlone = (await windows.TakeAsync(name, [minute], CancellationToken.None))!.Value;
        var longest = (await windows.TakeAsync(name, [minute, day], CancellationToken.None))!.Value;

        await Assert.That(both.IsTaken).IsTrue();
        await Assert.That(refused.IsTaken).IsFalse();

        // The day refused, so the minute still has its second one.
        await Assert.That(minuteAlone.IsTaken).IsTrue();

        // Both are used up now: the wait is for the last of them.
        await Assert.That(longest.RetryAfter).IsEqualTo(TimeSpan.FromHours(12));
    }

    [Test]
    public async Task WindowsOfOneName_ThatDifferOnlyInHowTheyMove_AreCountedApart()
    {
        // The segment of the hour that slides is as long as the whole minute that does not.
        Clock clock = new(Noon);
        await using var replica = Replica(clock);
        var windows = replica.GetRequiredService<ISharedWindows>();
        SharedWindow hour = new(Limit: 2, TimeSpan.FromHours(1), Slides: true);
        SharedWindow minute = new(Limit: 100, Minute, Slides: false);
        var name = Name();
        List<bool> taken = [];

        for (var asked = 0; asked < 4; asked++)
        {
            taken.Add((await windows.TakeAsync(name, [hour, minute], CancellationToken.None))!.Value.IsTaken);
            clock.Advance(Minute);
        }

        await Assert.That(string.Join(' ', taken)).IsEqualTo("True True False False");
    }

    [Test]
    public async Task WindowOfTheDay_IsGoneWhenTheDayEnds()
    {
        await using var replica = Replica(new Clock(Noon.AddHours(11)));
        var name = Name();
        await using var connection = await ConnectionMultiplexer.ConnectAsync(valkey.ConnectionString);
        var server = connection.GetServer(connection.GetEndPoints()[0]);
        var before = await KeysAsync();

        await replica
            .GetRequiredService<ISharedWindows>()
            .TakeAsync(name, [new SharedWindow(Limit: 5, TimeSpan.FromDays(1), Slides: false)], CancellationToken.None);

        // Other tests write too; of the windows of a day, only this one is an hour from its end.
        var left = new List<TimeSpan?>();
        foreach (var key in (await KeysAsync()).Except(before, StringComparer.Ordinal))
        {
            if (key.Contains(":86400000:", StringComparison.Ordinal))
                left.Add(await connection.GetDatabase().KeyTimeToLiveAsync(key));
        }

        await Assert.That(left.Exists(time => time > TimeSpan.Zero && time <= TimeSpan.FromHours(1))).IsTrue();

        async Task<List<string>> KeysAsync()
        {
            List<string> keys = [];
            await foreach (var key in server.KeysAsync(pattern: "frappe:windows:*"))
                keys.Add(key.ToString());

            return keys;
        }
    }

    [Test]
    public async Task StoreThatHangs_IsNotAskedAgain_ForAMoment()
    {
        await using var hanging = new Valkey();
        await hanging.InitializeAsync();
        Clock clock = new(Noon);
        await using var replica = Replica(clock, hanging.ConnectionString);
        var window = Window(limit: 1);
        await Assert.That((await TakeAsync(replica, window))!.Value.IsTaken).IsTrue();

        await hanging.PauseAsync();
        var whileItHangs = await TakeAsync(replica, window);
        await hanging.UnpauseAsync();
        var rightAfter = await TakeAsync(replica, window);
        clock.Advance(TimeSpan.FromSeconds(6));
        var later = await TakeAsync(replica, window);

        await Assert.That(whileItHangs).IsNull();

        // It would answer now, and is not asked: while it hangs, only what asks at the end of a pause waits for it.
        await Assert.That(rightAfter).IsNull();
        await Assert.That(later!.Value.IsTaken).IsFalse();
    }

    [Test]
    public async Task StoreOutOfReach_AnswersNothing_AndFailsNothing()
    {
        await using var replica = Replica(new Clock(Noon), "127.0.0.1:1");

        var answer = await TakeAsync(replica, Window(limit: 1));

        await Assert.That(answer).IsNull();
    }

    private static string Name() => $"test:{Guid.NewGuid():N}";

    private static Asked Window(int limit) => new(Name(), new SharedWindow(limit, Minute, Slides: true));

    private static ValueTask<WindowAnswer?> TakeAsync(ServiceProvider replica, Asked window) =>
        replica.GetRequiredService<ISharedWindows>().TakeAsync(window.Name, [window.Window], CancellationToken.None);

    private ServiceProvider Replica(Clock clock, string? connectionString = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([
                new($"{CacheOptions.Section}:ConnectionString", connectionString ?? valkey.ConnectionString),
            ])
            .Build();
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(clock)
            .AddFrappeCaching(configuration)
            .BuildServiceProvider(validateScopes: true);
    }

    private sealed record Asked(string Name, SharedWindow Window);
}
