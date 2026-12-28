using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Owners.MailOwnerRemoved;

/// <summary>The mail to whoever stopped being an owner: its design is here, its texts are in the files next to it.</summary>
internal static class OwnerRemovedMail
{
    private static readonly InlineImage Logo = InlineImage.Of<OwnerRemovedTexts>("logo", "logo.png");

    private static readonly Html Style = Html.Of(
        $$"""
        <style>
        .page { margin: 0; padding: 24px 14px; background: #efefed; }
        .card { max-width: 460px; margin: 0 auto; padding: 36px 30px 28px; background: #ffffff; color: #111111; font-family: -apple-system, "Helvetica Neue", Helvetica, Arial, sans-serif; }
        .logo { display: block; border: 0; }
        .title { margin: 22px 0 0; font-size: 30px; line-height: 1.08; font-weight: 700; letter-spacing: -0.025em; }
        .text { margin: 22px 0 0; font-size: 15px; line-height: 1.5; color: #3a3a38; }
        .footer { margin: 22px 0 0; padding: 14px 0 0; border-top: 1px solid #e2e2df; font-size: 12px; line-height: 1.5; color: #6b6b68; }
        @media (prefers-color-scheme: dark) {
          .page { background: #000000 !important; }
          .card { background: #141414 !important; color: #f2f2f2 !important; }
          .logo { filter: invert(1) !important; }
          .text { color: #c9c9c6 !important; }
          .footer { color: #9a9a97 !important; border-color: #2c2c2c !important; }
        }
        </style>
        """
    );

    public static Notification Write(string to, IdentityPerson removedBy, string business, Locale locale)
    {
        var texts = Texts.Of(OwnerRemovedTexts.ResourceManager, locale);
        var title = texts.Get(nameof(OwnerRemovedTexts.Title), Unlinked.Of(business));
        var body = texts.Get(nameof(OwnerRemovedTexts.Body), Unlinked.Of(PersonName.Of(removedBy)));
        var footer = texts.Get(nameof(OwnerRemovedTexts.Footer));
        return new(new EmailRecipient(to), title, $"{title}\n\n{body}\n\n{footer}")
        {
            Html = Html.Of(
                $$"""
                <!doctype html>
                <html lang="{{texts.Locale.Value}}">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width">
                <meta name="color-scheme" content="light dark">
                <title>{{title}}</title>
                {{Style}}
                </head>
                <body class="page">
                <div class="card">
                <img class="logo" src="cid:logo" alt="Frappé" width="84" height="84">
                <h1 class="title">{{title}}</h1>
                <p class="text">{{body}}</p>
                <p class="footer">{{footer}}</p>
                </div>
                </body>
                </html>
                """
            ),
            Images = [Logo],
        };
    }
}
