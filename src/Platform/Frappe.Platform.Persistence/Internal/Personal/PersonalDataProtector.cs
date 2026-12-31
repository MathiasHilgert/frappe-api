using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>
/// AES-256-GCM with a key derived per tenant, and one more for the rows of no tenant. Every ciphertext starts with the id of its master key
/// (<c>k2:...</c>) and is bound to its tenant, table, column and row, so a value copied anywhere else does not
/// decrypt.
/// </summary>
internal sealed class PersonalDataProtector
{
    /// <summary>
    /// Whose the values of a <see cref="GlobalAccess.Private"/> table are. No tenant has this id, so none of them
    /// shares a key with those rows.
    /// </summary>
    public static readonly Guid NoTenant = Guid.Empty;

    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const char Separator = ':';

    private static readonly byte[] EncryptionInfo = "frappe.personal.encryption"u8.ToArray();
    private static readonly byte[] LookupInfo = "frappe.personal.lookup"u8.ToArray();

    private readonly Dictionary<string, byte[]> _keys = new(StringComparer.Ordinal);
    private readonly string _currentKeyId;
    private readonly byte[]? _lookupKey;

    public PersonalDataProtector(IOptions<PersonalDataOptions> options)
    {
        var value = options.Value;
        foreach (var (id, key) in value.Keys)
        {
            // It is written at the beginning of every ciphertext, also where only ASCII is kept.
            if (id.Length == 0 || !id.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_' or '.'))
                throw new InvalidOperationException(
                    $"{PersonalDataOptions.Section}:Keys: '{id}' is not a valid key id: it has letters from a to z, digits, '-', '_' and '.'."
                );

            _keys[id] = Decode(key, $"{PersonalDataOptions.Section}:Keys:{id}");
        }

        _currentKeyId = value.CurrentKeyId;
        if (_keys.Count > 0 && !_keys.ContainsKey(_currentKeyId))
        {
            throw new InvalidOperationException(
                $"{PersonalDataOptions.Section}:CurrentKeyId '{_currentKeyId}' is not one of the configured keys."
            );
        }

        if (value.LookupKey.Length > 0)
            _lookupKey = Decode(value.LookupKey, $"{PersonalDataOptions.Section}:LookupKey");
    }

    /// <summary>The id of the key new values are protected with.</summary>
    public string CurrentKeyId => _currentKeyId;

    public string Protect(Guid tenant, PersonalLocation location, string plaintext)
    {
        Span<byte> nonce = stackalloc byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);
        return Protect(tenant, location, plaintext, nonce);
    }

    /// <summary>The same, of what may be no text.</summary>
    public string Protect(Guid tenant, PersonalLocation location, ReadOnlySpan<byte> plain)
    {
        Span<byte> nonce = stackalloc byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);
        return Protect(tenant, location, plain, nonce);
    }

    /// <summary>Decrypts a value. It throws when the value was moved, tampered with or encrypted with an unknown key.</summary>
    public string Unprotect(Guid tenant, PersonalLocation location, string protectedValue) =>
        Encoding.UTF8.GetString(UnprotectBytes(tenant, location, protectedValue));

    /// <inheritdoc cref="Unprotect"/>
    public byte[] UnprotectBytes(Guid tenant, PersonalLocation location, string protectedValue)
    {
        var separator = protectedValue.IndexOf(Separator, StringComparison.Ordinal);
        if (separator <= 0 || !_keys.TryGetValue(protectedValue[..separator], out var master))
            throw new CryptographicException(
                $"The value at {location} was encrypted with a key that is not configured."
            );

        var payload = Convert.FromBase64String(protectedValue[(separator + 1)..]);
        if (payload.Length < NonceSize + TagSize)
            throw new CryptographicException($"The value at {location} is not a valid ciphertext.");

        var plain = new byte[payload.Length - NonceSize - TagSize];
        using var aes = new AesGcm(Derive(master, tenant, EncryptionInfo), TagSize);
        aes.Decrypt(
            payload.AsSpan(0, NonceSize),
            payload.AsSpan(NonceSize, plain.Length),
            payload.AsSpan(NonceSize + plain.Length),
            plain,
            location.AssociatedData(tenant)
        );
        return plain;
    }

    /// <summary>The HMAC-SHA256 of a value under the tenant's lookup key: equal values never correlate across tenants.</summary>
    public byte[] Hash(Guid tenant, string value)
    {
        if (_lookupKey is null)
        {
            throw new InvalidOperationException(
                $"Personal data cannot be looked up: {PersonalDataOptions.Section}:LookupKey is not configured."
            );
        }

        return HMACSHA256.HashData(Derive(_lookupKey, tenant, LookupInfo), Encoding.UTF8.GetBytes(value));
    }

    /// <summary>Encrypts with a given nonce. Only known-answer tests choose the nonce.</summary>
    internal string Protect(Guid tenant, PersonalLocation location, string plaintext, ReadOnlySpan<byte> nonce) =>
        Protect(tenant, location, Encoding.UTF8.GetBytes(plaintext), nonce);

    private static byte[] Derive(byte[] master, Guid tenant, byte[] info) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, master, KeySize, salt: tenant.ToByteArray(bigEndian: true), info);

    private static byte[] Decode(string base64, string setting)
    {
        Span<byte> key = stackalloc byte[KeySize + 1];
        if (!Convert.TryFromBase64String(base64, key, out var written) || written != KeySize)
            throw new InvalidOperationException($"{setting} must be a 256-bit key in Base64.");

        return key[..KeySize].ToArray();
    }

    private string Protect(Guid tenant, PersonalLocation location, ReadOnlySpan<byte> plain, ReadOnlySpan<byte> nonce)
    {
        if (!_keys.TryGetValue(_currentKeyId, out var master))
        {
            throw new InvalidOperationException(
                $"Personal data cannot be stored: {PersonalDataOptions.Section}:Keys and CurrentKeyId are not configured."
            );
        }

        var payload = new byte[NonceSize + plain.Length + TagSize];
        nonce.CopyTo(payload);
        using var aes = new AesGcm(Derive(master, tenant, EncryptionInfo), TagSize);
        aes.Encrypt(
            nonce,
            plain,
            payload.AsSpan(NonceSize, plain.Length),
            payload.AsSpan(NonceSize + plain.Length),
            location.AssociatedData(tenant)
        );
        return _currentKeyId + Separator + Convert.ToBase64String(payload);
    }
}
