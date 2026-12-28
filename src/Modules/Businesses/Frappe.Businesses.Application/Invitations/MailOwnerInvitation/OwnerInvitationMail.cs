using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations.MailOwnerInvitation;

/// <summary>The mail with the link to an invitation: its design is here, its texts are in the files next to it.</summary>
internal static class OwnerInvitationMail
{
    private static readonly InlineImage Logo = InlineImage.Of<OwnerInvitationTexts>("logo", "logo.png");

    private static readonly Html Style = Html.Of(
        $$"""
        <style>
        .page { margin: 0; padding: 24px 14px; background: #efefed; }
        .card { max-width: 460px; margin: 0 auto; padding: 36px 30px 28px; background: #ffffff; color: #111111; font-family: -apple-system, "Helvetica Neue", Helvetica, Arial, sans-serif; }
        .logo { display: block; border: 0; }
        .title { margin: 22px 0 0; font-size: 30px; line-height: 1.08; font-weight: 700; letter-spacing: -0.025em; }
        .text { margin: 22px 0 0; font-size: 15px; line-height: 1.5; color: #3a3a38; }
        .action { margin: 22px 0 0; }
        .button { display: block; padding: 14px 18px; border-radius: 6px; background: #111111; color: #ffffff; text-align: center; font-size: 15px; font-weight: 600; text-decoration: none; }
        .footer { margin: 22px 0 0; padding: 14px 0 0; border-top: 1px solid #e2e2df; font-size: 12px; line-height: 1.5; color: #6b6b68; }
        .about { margin: 14px 0 0; font-size: 12px; line-height: 1.5; color: #6b6b68; }
        @media (prefers-color-scheme: dark) {
          .page { background: #000000 !important; }
          .card { background: #141414 !important; color: #f2f2f2 !important; }
          .logo { filter: invert(1) !important; }
          .text { color: #c9c9c6 !important; }
          .button { background: #f2f2f2 !important; color: #111111 !important; }
          .footer { color: #9a9a97 !important; border-color: #2c2c2c !important; }
          .about { color: #9a9a97 !important; }
        }
        </style>
        """
    );

    public static Notification Write(
        string to,
        IdentityPerson invitedBy,
        string business,
        DateTimeOffset expiresAt,
        Locale locale,
        Uri page
    )
    {
        var texts = Texts.Of(OwnerInvitationTexts.ResourceManager, locale);
        var title = texts.Get(
            nameof(OwnerInvitationTexts.Title),
            Unlinked.Of(PersonName.Of(invitedBy)),
            Unlinked.Of(business)
        );
        var body = texts.Get(nameof(OwnerInvitationTexts.Body));
        var button = texts.Get(nameof(OwnerInvitationTexts.Button));
        var footer = texts.Get(
            nameof(OwnerInvitationTexts.Footer),
            LastSafeDay(expiresAt),
            Unlinked.Of(invitedBy.GivenName)
        );
        var about = texts.Get(nameof(OwnerInvitationTexts.About));
        return new(
            new EmailRecipient(to),
            title,
            $"{title}\n\n{body}\n\n{button}: {page.AbsoluteUri}\n\n{footer}\n\n{about}"
        )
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
                <p class="action"><a class="button" href="{{page.AbsoluteUri}}">{{button}}</a></p>
                <p class="footer">{{footer}}</p>
                <p class="about">{{about}}</p>
                </div>
                </body>
                </html>
                """
            ),
            Images = [Logo],
        };
    }

    /// <summary>
    /// The day it is everywhere, or the one before, when it expires. Nobody knows where the reader is, and whoever is told a
    /// later day than the true one comes too late.
    /// </summary>
    private static DateOnly LastSafeDay(DateTimeOffset expiresAt) =>
        DateOnly.FromDateTime(expiresAt.ToOffset(TimeSpan.FromHours(-12)).DateTime);
}
