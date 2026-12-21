using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>
/// Makes a design readable where a mail is read. Some clients drop what a <c>style</c> element says, so its rules are
/// copied into each tag; what only that element can say, such as the colours of the dark mode, stays in it.
/// </summary>
internal static class EmailDesign
{
    public static string? Render(Notification notification) =>
        notification.Html is { } html
            ? PreMailer
                .Net.PreMailer.MoveCssInline(html.ToString(), removeStyleElements: true, preserveMediaQueries: true)
                .Html
            : null;
}
