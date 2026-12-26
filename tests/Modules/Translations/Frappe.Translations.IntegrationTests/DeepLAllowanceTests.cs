using Frappe.Platform.Caching;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Infrastructure.DeepL;
using Microsoft.Extensions.Options;

namespace Frappe.Translations.IntegrationTests;

public sealed class DeepLAllowanceTests
{
    [Test]
    [Arguments("Now", 35)]
    [Arguments("Later", 28)]
    public async Task WhatCanWait_LeavesRoomToWhoeverIsWaiting_InTheSameWindow(string haste, int limit)
    {
        Windows windows = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        var wait = await Allowance(windows).TakeAsync(Enum.Parse<Haste>(haste), CancellationToken.None);

        await Assert.That(wait).IsNull();
        await Assert.That(windows.Asked).IsEqualTo(("translations.deepl", limit, TimeSpan.FromSeconds(30)));
    }

    [Test]
    public async Task FullWindow_SaysHowLong_AndAStoreThatDoesNotAnswerHoldsNobody()
    {
        var full = await Allowance(new(new WindowAnswer(IsTaken: false, TimeSpan.FromSeconds(7))))
            .TakeAsync(Haste.Later, CancellationToken.None);
        var silent = await Allowance(new(answer: null)).TakeAsync(Haste.Later, CancellationToken.None);

        await Assert.That(full).IsEqualTo(TimeSpan.FromSeconds(7));
        await Assert.That(silent).IsNull();
    }

    private static DeepLAllowance Allowance(Windows windows) => new(windows, Options.Create(new DeepLOptions()));

    private sealed class Windows(WindowAnswer? answer) : ISharedWindows
    {
        public (string Name, int Limit, TimeSpan Length) Asked { get; private set; }

        public ValueTask<WindowAnswer?> TakeAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        )
        {
            Asked = (name, windows[0].Limit, windows[0].Length);
            return ValueTask.FromResult(answer);
        }

        public ValueTask<TimeSpan?> WaitAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        ) => ValueTask.FromResult<TimeSpan?>(null);

        public ValueTask ForgetAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        ) => ValueTask.CompletedTask;
    }
}
