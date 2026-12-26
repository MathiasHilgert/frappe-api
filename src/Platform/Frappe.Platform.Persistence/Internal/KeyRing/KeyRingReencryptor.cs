using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.KeyRing;

/// <summary>
/// Protects with the current master key what an older one protects in the ring, and what was stored before the ring was
/// protected at all. The keys are the same afterwards, so what they protected is still read.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the name of the platform's own table is interpolated. Every value is a parameter."
)]
internal sealed partial class KeyRingReencryptor(
    NpgsqlDataSource dataSource,
    PersonalDataProtector protector,
    ILogger<KeyRingReencryptor> logger
)
{
    private const string Table = $"{PlatformSchema.Name}.{PlatformSchema.DataProtectionKeys}";

    // How Data Protection marks, in what it stores, a secret that is protected and one that is not.
    private static readonly XNamespace Marks = "http://schemas.asp.net/2015/03/dataProtection";
    private static readonly XName Encrypted = Marks + "encryptedSecret";
    private static readonly XName DecryptedBy = "decryptorType";
    private static readonly XName InTheClear = Marks + "requiresEncryption";

    /// <summary>Renews the whole ring, which has a key for each three months.</summary>
    /// <returns>How many keys could not be read with any configured key. They are left as they are.</returns>
    public async Task<int> ReencryptAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var unreadable = 0;
        foreach (var (id, stored) in await ReadAsync(connection, transaction, cancellationToken))
        {
            try
            {
                if (Renew(stored) is { } renewed)
                    await StoreAsync(connection, transaction, id, renewed, cancellationToken);
            }
            catch (Exception exception) when (exception is CryptographicException or FormatException or XmlException)
            {
                Log.Unreadable(logger, exception, id);
                unreadable++;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return unreadable;
    }

    private static async Task<List<(int Id, string Xml)>> ReadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            $"SELECT id, xml FROM {Table} WHERE xml IS NOT NULL ORDER BY id FOR UPDATE",
            connection,
            transaction
        );
        List<(int Id, string Xml)> ring = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            ring.Add((reader.GetInt32(0), reader.GetString(1)));

        return ring;
    }

    private static async Task StoreAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        int id,
        string xml,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            $"UPDATE {Table} SET xml = $1 WHERE id = $2",
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = xml });
        command.Parameters.Add(new NpgsqlParameter { Value = id });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static bool IsOurs(XElement secret) =>
        secret
            .Attribute(DecryptedBy)
            ?.Value.StartsWith($"{typeof(KeyRingDecryptor).FullName},", StringComparison.Ordinal)
            is true;

    /// <summary>The key with its secrets under the current master key; <see langword="null"/> when they already are.</summary>
    private string? Renew(string stored)
    {
        var key = XElement.Parse(stored);
        var old = key.Descendants(Encrypted)
            .Where(IsOurs)
            .Select(secret => secret.Elements().SingleOrDefault() ?? throw new FormatException("A key has no secret."))
            .Where(secret => !KeyRingSecret.IsCurrent(protector, secret))
            .ToList();
        var clear = key.Descendants().Where(element => (bool?)element.Attribute(InTheClear) is true).ToList();
        if (old.Count + clear.Count == 0)
            return null;

        foreach (var secret in old)
            secret.ReplaceWith(KeyRingSecret.Protect(protector, KeyRingSecret.Unprotect(protector, secret)));

        foreach (var secret in clear)
        {
            secret.ReplaceWith(
                new XElement(
                    Encrypted,
                    new XAttribute(DecryptedBy, typeof(KeyRingDecryptor).AssemblyQualifiedName!),
                    KeyRingSecret.Protect(protector, secret)
                )
            );
        }

        return key.ToString(SaveOptions.DisableFormatting);
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The key {Id} of the Data Protection ring cannot be read with any configured key; it was left as it is."
        )]
        public static partial void Unreadable(ILogger logger, Exception exception, int id);
    }
}
