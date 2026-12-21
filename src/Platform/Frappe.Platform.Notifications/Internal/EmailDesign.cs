using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>
/// Makes a design readable where a mail is read. Some clients drop what a <c>style</c> element says, so its rules are
/// copied into each tag. Only the <c>@media</c> ones stay in it, such as the colours of the dark mode; any other rule
/// that no tag can carry is lost.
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
