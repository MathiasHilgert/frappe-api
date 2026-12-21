using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Frappe.Identity.Domain.Sessions;

/// <summary>
/// What whoever holds a session sends with each request. It says nothing of them, and it is told once: only its hash
/// is kept. It has 256 random bits, so a hash made to be slow would add nothing.
/// </summary>
internal sealed record SessionToken
{
    private const int Bytes = 32;

    private SessionToken(string value) => Value = value;

    public string Value { get; }

    public static SessionToken New() => new(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Bytes)));

    /// <summary>
    /// The token somebody sends; none when it does not look like one, and there is nothing to look for.
    /// </summary>
    public static SessionToken? Read(string value) =>
        Base64Url.IsValid(value, out var bytes) && bytes == Bytes ? new(value) : null;

    public byte[] Hash() => SHA256.HashData(Encoding.UTF8.GetBytes(Value));

    // It opens a session: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
