using System.Net;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>
/// Puts the email in the local inbox over its HTTP API. Mailpit remembers no keys, so the key travels as the
/// Message-ID and is looked up first: locally a retry behaves as it does in production.
/// </summary>
internal sealed class MailpitChannel(HttpClient client, IOptions<EmailOptions> options) : INotificationChannel
{
    public bool Reaches(Recipient recipient) => recipient is EmailRecipient;

    public async ValueTask<Result> SendAsync(
        string idempotencyKey,
        Notification notification,
        CancellationToken cancellationToken
    )
    {
        var messageId = $"{idempotencyKey}@frappe";
        if (await IsSentAsync(messageId, cancellationToken))
            return Result.Success;

        var settings = options.Value;
        using var response = await client.PostAsJsonAsync(
            new Uri("api/v1/send", UriKind.Relative),
            new
            {
                From = new { Email = settings.From, Name = settings.FromName ?? string.Empty },
                To = new[] { new { Email = ((EmailRecipient)notification.To).Address } },
                notification.Subject,
                notification.Text,
                Html = EmailDesign.Render(notification) ?? string.Empty,
                Attachments = notification.Images.Select(image => new
                {
                    Filename = $"{image.Id}.png",
                    Content = Convert.ToBase64String(image.Png.Span),
                    InlineImage.ContentType,
                    ContentID = image.Id,
                }),
                Headers = new Dictionary<string, string>(StringComparer.Ordinal) { ["Message-ID"] = $"<{messageId}>" },
            },
            PascalCase.Options,
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return NotificationErrors.Rejected;

        response.EnsureSuccessStatusCode();
        return Result.Success;
    }

    private async Task<bool> IsSentAsync(string messageId, CancellationToken cancellationToken)
    {
        var query = Uri.EscapeDataString($"message-id:\"{messageId}\"");
        var found = await client.GetFromJsonAsync<SearchResult>(
            new Uri($"api/v1/search?query={query}&limit=1", UriKind.Relative),
            cancellationToken
        );
        return found is { Messages.Count: > 0 };
    }

    private sealed record SearchResult(IReadOnlyList<FoundMessage> Messages);

    private sealed record FoundMessage(string Id);
}
