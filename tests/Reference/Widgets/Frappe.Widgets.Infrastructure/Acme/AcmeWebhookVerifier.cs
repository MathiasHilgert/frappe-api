using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Microsoft.Extensions.Options;

namespace Frappe.Widgets.Infrastructure.Acme;

/// <summary>
/// Acme signs <c>&lt;notification id&gt;.&lt;body&gt;</c> with HMAC-SHA256 and sends the signature in hex. The
/// id is inside the signature, so a captured delivery cannot be replayed under another id. Only this adapter
/// knows the format.
/// </summary>
internal sealed class AcmeWebhookVerifier(IOptions<AcmeOptions> options) : IWebhookVerifier
{
    public const string IdHeader = "Acme-Notification-Id";
    public const string SignatureHeader = "Acme-Signature";

    public string Provider => "acme";

    public ValueTask<WebhookVerification> VerifyAsync(WebhookDelivery delivery, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return ValueTask.FromResult(Verify(delivery));
    }

    private WebhookVerification Verify(WebhookDelivery delivery)
    {
        if (
            !delivery.Headers.TryGetValue(IdHeader, out var id)
            || string.IsNullOrWhiteSpace(id)
            || !delivery.Headers.TryGetValue(SignatureHeader, out var signature)
        )
            return WebhookVerification.Rejected;

        Span<byte> given = stackalloc byte[HMACSHA256.HashSizeInBytes];
        if (
            Convert.FromHexString(signature, given, out _, out var written) != OperationStatus.Done
            || written != given.Length
        )
            return WebhookVerification.Rejected;

        using var hmac = IncrementalHash.CreateHMAC(
            HashAlgorithmName.SHA256,
            Encoding.UTF8.GetBytes(options.Value.WebhookSecret)
        );
        hmac.AppendData(Encoding.UTF8.GetBytes(id + "."));
        hmac.AppendData(delivery.Body.Span);
        Span<byte> expected = stackalloc byte[HMACSHA256.HashSizeInBytes];
        hmac.GetHashAndReset(expected);

        return CryptographicOperations.FixedTimeEquals(expected, given)
            ? WebhookVerification.Verified(id)
            : WebhookVerification.Rejected;
    }
}
