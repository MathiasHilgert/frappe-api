using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.NotifyCalibrated;

internal sealed class WidgetCalibratedComposer(IWidgetRepository widgets, ICurrentLocale current)
    : INotificationComposer<WidgetCalibratedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        WidgetCalibratedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var widget = await widgets.GetAsync(new WidgetId(notification.WidgetId), cancellationToken);
        if (widget?.Contact is not { } contact)
            return Result.Of<Notification?>(null);

        var name = widget.Name.Value;
        var texts = Texts.Of(CalibratedTexts.ResourceManager, current.Locale);
        return new Notification(
            new EmailRecipient(contact.Value),
            texts.Get(nameof(CalibratedTexts.Subject), name),
            texts.Get(nameof(CalibratedTexts.Body), name)
        );
    }
}
