using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Mails;

/// <summary>How every mail of a business looks. Each one brings its words, from the files next to it.</summary>
/// <param name="Business">The business it is about. Its logo is on top, or the one of Frappé when it has none.</param>
/// <param name="Locale">The language its words are in.</param>
/// <param name="Title">What happened. It is the subject too.</param>
/// <param name="Body">What it means for whoever reads it.</param>
internal sealed record BusinessMail(MailedBusiness Business, Locale Locale, string Title, string Body)
{
    private static readonly Html Nothing = Html.Of($"");

    private static readonly InlineImage Frappe = InlineImage.Of<BusinessMail>("logo", "logo.png");

    private static readonly Html Ours = Html.Of(
        $"<img class=\"logo\" src=\"cid:logo\" alt=\"Frappé\" width=\"84\" height=\"84\">"
    );

    private static readonly Html Style = Html.Of(
        $$"""
        <style>
        .page { margin: 0; padding: 24px 14px; background: #efefed; }
        .card { max-width: 460px; margin: 0 auto; padding: 36px 30px 28px; background: #ffffff; color: #111111; font-family: -apple-system, "Helvetica Neue", Helvetica, Arial, sans-serif; }
        .logo { display: block; border: 0; }
        .theirs { display: block; border: 0; max-width: 84px; max-height: 84px; }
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
          .theirs { background: #ffffff !important; }
          .text { color: #c9c9c6 !important; }
          .button { background: #f2f2f2 !important; color: #111111 !important; }
          .footer { color: #9a9a97 !important; border-color: #2c2c2c !important; }
          .about { color: #9a9a97 !important; }
        }
        </style>
        """
    );

    /// <summary>Where to go on; none when there is nothing to do.</summary>
    public BusinessMailButton? Button { get; init; }

    /// <summary>What matters less: until when it is good, or what to do when it was not them.</summary>
    public string? Footer { get; init; }

    /// <summary>What Frappé is, for whoever does not know it.</summary>
    public string? About { get; init; }

    public Notification To(string address) =>
        new(new EmailRecipient(address), Title, Text())
        {
            Html = Html.Of(
                $$"""
                <!doctype html>
                <html lang="{{Locale.Value}}">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width">
                <meta name="color-scheme" content="light dark">
                <title>{{Title}}</title>
                {{Style}}
                </head>
                <body class="page">
                <div class="card">
                {{(
                    Business.Logo is null
                        ? Ours
                        : Html.Of($"<img class=\"theirs\" src=\"cid:logo\" alt=\"{Unlinked.Of(Business.Name)}\">")
                )}}
                <h1 class="title">{{Title}}</h1>
                <p class="text">{{Body}}</p>
                {{(Button is null ? Nothing : ActionOf(Button))}}
                {{(Footer is null ? Nothing : Html.Of($"<p class=\"footer\">{Footer}</p>"))}}
                {{(About is null ? Nothing : Html.Of($"<p class=\"about\">{About}</p>"))}}
                </div>
                </body>
                </html>
                """
            ),
            Images = [Business.Logo is { } theirs ? new InlineImage(Frappe.Id, theirs) : Frappe],
        };

    /// <summary>It says who did what, so none of it is for a log.</summary>
    public override string ToString() => nameof(BusinessMail);

    private static Html ActionOf(BusinessMailButton button) =>
        Html.Of($"<p class=\"action\"><a class=\"button\" href=\"{button.Page.AbsoluteUri}\">{button.Text}</a></p>");

    /// <summary>Nobody presses a button in a plain text: an address of mail is written as somebody would type it.</summary>
    private static string AddressOf(Uri page) =>
        string.Equals(page.Scheme, Uri.UriSchemeMailto, StringComparison.Ordinal)
            ? $"{page.UserInfo}@{page.Host}"
            : page.AbsoluteUri;

    private string Text()
    {
        string?[] parts =
        [
            Title,
            Body,
            Button is null ? null : $"{Button.Text}: {AddressOf(Button.Page)}",
            Footer,
            About,
        ];
        return string.Join("\n\n", parts.OfType<string>());
    }
}
