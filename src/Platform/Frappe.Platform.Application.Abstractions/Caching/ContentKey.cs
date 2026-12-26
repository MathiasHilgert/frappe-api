using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>
/// The key of a value worked out from a content and from nothing else. It is a hash of everything the value depends on,
/// so whoever asks for it already has all of it, and nobody reads the content in the key.
/// </summary>
public sealed record ContentKey
{
    /// <summary>Owns these keys. A tenant is a UUID and a global value is of <c>global</c>, so none is another's.</summary>
    private const string Content = "content";

    private ContentKey(string value) => Value = value;

    public string Value { get; }

    /// <summary>The key of a value.</summary>
    /// <param name="name">What is remembered, starting with its module: <c>translations.text</c>.</param>
    /// <param name="content">
    /// Everything the value depends on, in order, the version of the rules that make it included. What is left out would
    /// be answered with the value of something else.
    /// </param>
    public static ContentKey Of(string name, params IReadOnlyList<string> content)
    {
        CacheKeys.RequireName(name);
        ArgumentNullException.ThrowIfNull(content);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[sizeof(int)];
        foreach (var part in content)
        {
            // With its length before it, no part can pass for two.
            var bytes = Encoding.UTF8.GetBytes(part);
            BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
            hash.AppendData(length);
            hash.AppendData(bytes);
        }

        return new($"{Content}:{name}:{Convert.ToHexStringLower(hash.GetHashAndReset())}");
    }

    public override string ToString() => Value;
}
