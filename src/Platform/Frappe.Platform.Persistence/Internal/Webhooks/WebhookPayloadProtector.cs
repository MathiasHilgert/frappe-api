using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Webhooks;

/// <summary>
/// AES-256-GCM under a platform-level key. Every ciphertext is bound to its provider and notification id, so a
/// payload copied to another row does not decrypt. The stored value is nonce, ciphertext, tag.
/// </summary>
internal sealed class WebhookPayloadProtector(IOptions<WebhookOptions> options)
{
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static bool IsKey(string? value)
    {
        Span<byte> key = stackalloc byte[KeySize + 1];
        return value is not null && Convert.TryFromBase64String(value, key, out var written) && written == KeySize;
    }

    /// <summary>Encrypts a payload with the current key and says which key that is.</summary>
    public (string KeyId, byte[] Protected) Protect(WebhookNotification notification, ReadOnlySpan<byte> payload)
    {
        var keyId = options.Value.CurrentKeyId;
        var result = new byte[NonceSize + payload.Length + TagSize];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(Key(keyId), TagSize);
        aes.Encrypt(
            nonce,
            payload,
            result.AsSpan(NonceSize, payload.Length),
            result.AsSpan(NonceSize + payload.Length),
            AssociatedData(notification)
        );
        return (keyId, result);
    }

    /// <summary>Decrypts what <see cref="Protect"/> produced for the same notification.</summary>
    public byte[] Unprotect(WebhookNotification notification, string keyId, ReadOnlySpan<byte> value)
    {
        if (value.Length < NonceSize + TagSize)
            throw new CryptographicException("The stored webhook payload is not a ciphertext.");

        var payload = new byte[value.Length - NonceSize - TagSize];
        using var aes = new AesGcm(Key(keyId), TagSize);
        aes.Decrypt(
            value[..NonceSize],
            value.Slice(NonceSize, payload.Length),
            value[^TagSize..],
            payload,
            AssociatedData(notification)
        );
        return payload;
    }

    /// <summary>The provider's length comes first, so no provider and id can be read as another pair.</summary>
    private static byte[] AssociatedData(WebhookNotification notification) =>
        Encoding.UTF8.GetBytes(
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{notification.Provider.Length}:{notification.Provider}:{notification.NotificationId}"
            )
        );

    private byte[] Key(string keyId) =>
        options.Value.Keys.TryGetValue(keyId, out var key) && IsKey(key)
            ? Convert.FromBase64String(key)
            : throw new CryptographicException($"{WebhookOptions.Section}:Keys has no usable key '{keyId}'.");
}
