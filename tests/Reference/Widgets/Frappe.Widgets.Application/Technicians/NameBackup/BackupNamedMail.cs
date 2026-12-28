using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Technicians.NameBackup;

/// <summary>The whole mail: its design is here, its texts are in the files next to it.</summary>
internal static class BackupNamedMail
{
    private static readonly InlineImage Wrench = InlineImage.Of<BackupNamedNotification>("wrench", "wrench.png");

    public static Notification Write(ContactEmail to, string technician, Locale locale)
    {
        var texts = Texts.Of(BackupNamedTexts.ResourceManager, locale);
        var title = texts.Get(nameof(BackupNamedTexts.Title), technician);
        var body = texts.Get(nameof(BackupNamedTexts.Body));
        var footer = texts.Get(nameof(BackupNamedTexts.Footer));
        return new(
            new EmailRecipient(to.Value),
            texts.Get(nameof(BackupNamedTexts.Subject)),
            $"{title}\n\n{body}\n\n{footer}"
        )
        {
            Html = Html.Of(
                $$"""
                <!doctype html>
                <html lang="{{texts.Locale.Value}}">
                <head>
                <meta charset="utf-8">
                <meta name="color-scheme" content="light dark">
                <style>
                .page { background: #ffffff; color: #111111; font-family: Helvetica, Arial, sans-serif; padding: 24px; }
                .title { font-size: 24px; }
                .footer { color: #666666; font-size: 12px; }
                @media (prefers-color-scheme: dark) { .page { background: #000000 !important; color: #ffffff !important; } }
                </style>
                </head>
                <body class="page">
                <img src="cid:wrench" alt="Widgets" width="48" height="48">
                <h1 class="title">{{title}}</h1>
                <p>{{body}}</p>
                <p class="footer">{{footer}}</p>
                </body>
                </html>
                """
            ),
            Images = [Wrench],
        };
    }
}
