using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Options;
using Resend;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>Sends email through Resend, which remembers an idempotency key for 24 hours.</summary>
internal sealed class ResendChannel(HttpClient client, IOptions<EmailOptions> options) : INotificationChannel
{
    public bool Reaches(Recipient recipient) => recipient is EmailRecipient;

    public async ValueTask<Result> SendAsync(
        string idempotencyKey,
        Notification notification,
        CancellationToken cancellationToken
    )
    {
        var settings = options.Value;
        var resend = ResendClient.Create(
            new ResendClientOptions
            {
                ApiToken = settings.ApiToken!,
                ApiUrl = settings.BaseAddress.AbsoluteUri.TrimEnd('/'),
                ThrowExceptions = true,
            },
            client
        );
        var email = new EmailMessage
        {
            From = new EmailAddress { Email = settings.From, DisplayName = settings.FromName },
            Subject = notification.Subject,
            TextBody = notification.Text,
            HtmlBody = EmailDesign.Render(notification),
        };
        email.To.Add(((EmailRecipient)notification.To).Address);
        if (notification.Images.Count > 0)
        {
            email.Attachments =
            [
                .. notification.Images.Select(image => new EmailAttachment
                {
                    Filename = $"{image.Id}.png",
                    Content = image.Png.ToArray(),
                    ContentType = InlineImage.ContentType,
                    ContentId = image.Id,
                }),
            ];
        }

        try
        {
            await resend.EmailSendAsync(idempotencyKey, email, cancellationToken);
            return Result.Success;
        }
        catch (ResendException exception) when (exception.ErrorType == ErrorType.InvalidIdempotentRequest)
        {
            // The key was used with other text: an earlier attempt did send it, and it was composed again since.
            return Result.Success;
        }
        catch (ResendException exception) when (IsPermanent(exception.ErrorType))
        {
            return NotificationErrors.Rejected;
        }
    }

    private static bool IsPermanent(ErrorType error) =>
        error
            is ErrorType.ValidationError
                or ErrorType.InvalidParameter
                or ErrorType.MissingRequiredField
                or ErrorType.InvalidFromAddress;
}
