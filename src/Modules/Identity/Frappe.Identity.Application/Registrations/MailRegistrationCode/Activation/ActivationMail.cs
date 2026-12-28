using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Application.Registrations.MailRegistrationCode.Activation;

/// <summary>
/// The whole mail with the code of a registration: its design is here, its texts are in the files next to it.
/// </summary>
internal static class ActivationMail
{
    private static readonly InlineImage Logo = InlineImage.Of<ActivationTexts>("logo", "logo.png");

    private static readonly Html Style = Html.Of(
        $$"""
        <style>
        .page { margin: 0; padding: 24px 14px; background: #efefed; }
        .card { max-width: 460px; margin: 0 auto; padding: 36px 30px 28px; background: #ffffff; color: #111111; font-family: -apple-system, "Helvetica Neue", Helvetica, Arial, sans-serif; }
        .preview { display: none; max-height: 0; overflow: hidden; }
        .logo { display: block; border: 0; }
        .title { margin: 22px 0 0; font-size: 30px; line-height: 1.08; font-weight: 700; letter-spacing: -0.025em; }
        .text { margin: 22px 0 0; font-size: 15px; line-height: 1.5; color: #3a3a38; }
        .digits { width: 100%; margin: 22px 0 0; border-collapse: separate; border-spacing: 6px 0; }
        .digit { width: 16%; padding: 10px 0; border: 2px solid #111111; border-radius: 6px; text-align: center; font-size: 30px; line-height: 1; font-weight: 700; }
        .action { margin: 22px 0 0; }
        .button { display: block; padding: 14px 18px; border-radius: 6px; background: #111111; color: #ffffff; text-align: center; font-size: 15px; font-weight: 600; text-decoration: none; }
        .meta { width: 100%; margin: 22px 0 0; border-collapse: collapse; border-top: 1px solid #e2e2df; font-size: 13px; color: #6b6b68; }
        .meta-start { padding: 14px 0 0; text-align: left; }
        .meta-end { padding: 14px 0 0; text-align: right; }
        .footer { margin: 22px 0 0; font-size: 12px; line-height: 1.5; color: #6b6b68; }
        @media (prefers-color-scheme: dark) {
          .page { background: #000000 !important; }
          .card { background: #141414 !important; color: #f2f2f2 !important; }
          .logo { filter: invert(1) !important; }
          .text { color: #c9c9c6 !important; }
          .digit { border-color: #f2f2f2 !important; }
          .button { background: #f2f2f2 !important; color: #111111 !important; }
          .meta { color: #9a9a97 !important; border-color: #2c2c2c !important; }
          .footer { color: #9a9a97 !important; }
        }
        </style>
        """
    );

    public static Notification Write(Email to, PersonName name, OneTimeCode code, Locale locale, Uri page)
    {
        var texts = Texts.Of(ActivationTexts.ResourceManager, locale);
        var preview = texts.Get(nameof(ActivationTexts.Preview));
        var title = texts.Get(nameof(ActivationTexts.Title));
        var body = texts.Get(nameof(ActivationTexts.Body), name.Value);
        var button = texts.Get(nameof(ActivationTexts.Button));
        var expires = texts.Get(nameof(ActivationTexts.Expires));
        var once = texts.Get(nameof(ActivationTexts.Once));
        var footer = texts.Get(nameof(ActivationTexts.Footer));
        var digits = code.Value;
        return new(
            new EmailRecipient(to.Value),
            texts.Get(nameof(ActivationTexts.Subject), digits),
            $"{title}\n\n{body}\n\n{digits}\n\n{button}: {page.AbsoluteUri}\n\n{expires}. {once}.\n\n{footer}"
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
                <div class="preview">{{preview}}</div>
                <div class="card">
                <img class="logo" src="cid:logo" alt="Frappé" width="84" height="84">
                <h1 class="title">{{title}}</h1>
                <p class="text">{{body}}</p>
                <table class="digits" role="presentation"><tr>
                <td class="digit">{{digits[..1]}}</td>
                <td class="digit">{{digits[1..2]}}</td>
                <td class="digit">{{digits[2..3]}}</td>
                <td class="digit">{{digits[3..4]}}</td>
                <td class="digit">{{digits[4..5]}}</td>
                <td class="digit">{{digits[5..]}}</td>
                </tr></table>
                <p class="action"><a class="button" href="{{page.AbsoluteUri}}">{{button}}</a></p>
                <table class="meta" role="presentation"><tr>
                <td class="meta-start">{{expires}}</td>
                <td class="meta-end">{{once}}</td>
                </tr></table>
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
