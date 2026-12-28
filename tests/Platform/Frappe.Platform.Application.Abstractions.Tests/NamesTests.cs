using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class NamesTests
{
    [Test]
    [Arguments("gadgets.split-part")]
    [Arguments("widgets.photos2")]
    public async Task Flag_IsItsModuleAndAFeatureInKebabCase(string name)
    {
        await Assert.That(new FeatureFlag(name).Name).IsEqualTo(name);
    }

    [Test]
    [Arguments("split-part")]
    [Arguments("gadgets.SplitPart")]
    [Arguments("gadgets.split_part")]
    [Arguments("gadgets.split-")]
    [Arguments("gadgets.part.split")]
    [Arguments("gadgets.split\n")]
    public async Task Flag_WithAnotherShape_IsRefused(string name)
    {
        var create = () => new FeatureFlag(name);

        await Assert.That(create).Throws<ArgumentException>();
    }

    [Test]
    public async Task Notification_NeverPrintsWhoOrWhat()
    {
        var notification = new Notification(new EmailRecipient("ana@example.test"), "Subject", "Text");

        await Assert.That($"{notification} {notification.To}").IsEqualTo("Notification ***");
    }
}
