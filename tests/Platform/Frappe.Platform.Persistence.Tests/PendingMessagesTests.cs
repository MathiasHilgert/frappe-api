using Frappe.Platform.Contracts;
using Frappe.Platform.Messaging;
using Frappe.Platform.Persistence.Internal.Messaging;

namespace Frappe.Platform.Persistence.Tests;

public sealed class PendingMessagesTests
{
    [Test]
    public async Task Deadline_IsRefused_WhenTheCommandDeclaresNoExpiryEvent()
    {
        // Nobody would ever hear that it expired.
        var pending = new PendingMessages(new MessageCatalog([]));

        var failure = await Assert
            .That(() => pending.Send(new PlainCommandV1(Guid.Empty), TimeSpan.FromMinutes(1)))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("[ExpiresWith]");
        pending.Send(new PlainCommandV1(Guid.Empty));
        await Assert.That(pending.Messages.Count).IsEqualTo(1);
    }

    [Command("platform.sample.do")]
    internal sealed record PlainCommandV1(Guid Id) : IIntegrationCommand;
}
