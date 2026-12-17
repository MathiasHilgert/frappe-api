using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Notifications.Tests;

public sealed class NotificationCatalogTests
{
    [Test]
    public async Task NotificationNobodyComposes_FailsTheStart()
    {
        var build = () => new NotificationCatalog([typeof(Orphan)]);

        var failure = await Assert.That(build).Throws<InvalidOperationException>();
        await Assert.That(failure!.Message).Contains(nameof(Orphan)).And.Contains("has 0");
    }

    [Test]
    public async Task NotificationComposedTwice_FailsTheStart()
    {
        var build = () => new NotificationCatalog([typeof(Orphan), typeof(First), typeof(Second)]);

        var failure = await Assert.That(build).Throws<InvalidOperationException>();
        await Assert.That(failure!.Message).Contains("has 2");
    }

    private sealed record Orphan : INotification;

    private abstract class Composer : INotificationComposer<Orphan>
    {
        public ValueTask<Result<Notification?>> ComposeAsync(
            Orphan notification,
            CancellationToken cancellationToken
        ) => ValueTask.FromResult(Result.Of<Notification?>(null));
    }

    private sealed class First : Composer;

    private sealed class Second : Composer;
}
