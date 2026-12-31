using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Mails;

/// <summary>How every mail of a branch looks. Each one brings its words, from the files next to it.</summary>
/// <param name="Branch">The branch it is about. The logo of its business is on top, or the one of Frappé when it has
/// none.</param>
/// <param name="Locale">The language its words are in.</param>
/// <param name="Title">What happened. It is the subject too.</param>
/// <param name="Body">What it means for whoever reads it.</param>
internal sealed record BranchMail(MailedBranch Branch, Locale Locale, string Title, string Body)
{
    private static readonly Html Nothing = Html.Of($"");

    private static readonly InlineImage Frappe = InlineImage.Of<BranchMail>("logo", "logo.png");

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
        @media (prefers-color-scheme: dark) {
          .page { background: #000000 !important; }
          .card { background: #141414 !important; color: #f2f2f2 !important; }
          .logo { filter: invert(1) !important; }
          .theirs { background: #ffffff !important; }
          .text { color: #c9c9c6 !important; }
          .button { background: #f2f2f2 !important; color: #111111 !important; }
          .footer { color: #9a9a97 !important; border-color: #2c2c2c !important; }
        }
        </style>
        """
    );

    /// <summary>Where to go on; none when there is nothing to do.</summary>
    public BranchMailButton? Button { get; init; }

    /// <summary>What matters less: until when it is good, or what to do when it was not them.</summary>
    public string? Footer { get; init; }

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
                    Branch.Logo is null
                        ? Ours
                        : Html.Of($"<img class=\"theirs\" src=\"cid:logo\" alt=\"{Unlinked.Of(Branch.BusinessName)}\">")
                )}}
                <h1 class="title">{{Title}}</h1>
                <p class="text">{{Body}}</p>
                {{(Button is null ? Nothing : ActionOf(Button))}}
                {{(Footer is null ? Nothing : Html.Of($"<p class=\"footer\">{Footer}</p>"))}}
                </div>
                </body>
                </html>
                """
            ),
            Images = [Branch.Logo is { } theirs ? new InlineImage(Frappe.Id, theirs) : Frappe],
        };

    /// <summary>It says who did what, so none of it is for a log.</summary>
    public override string ToString() => nameof(BranchMail);

    private static Html ActionOf(BranchMailButton button) =>
        Html.Of($"<p class=\"action\"><a class=\"button\" href=\"{button.Page.AbsoluteUri}\">{button.Text}</a></p>");

    private string Text()
    {
        string?[] parts = [Title, Body, Button is null ? null : $"{Button.Text}: {Button.Page.AbsoluteUri}", Footer];
        return string.Join("\n\n", parts.OfType<string>());
    }
}
