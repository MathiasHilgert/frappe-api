using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using Frappe.Businesses.Application.Invitations;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.Extensions.Options;

namespace Frappe.Businesses.Infrastructure.Invitations;

/// <summary>
/// The invitation, the number and an HMAC-SHA256 of both, whole: nobody makes one without the key. It opens an account and
/// a business, so it goes in the mail and nowhere else.
/// </summary>
internal sealed class KeyedInvitationLinks(IOptions<BusinessesOptions> options) : IInvitationLinks
{
    private const int LinkBytes = 16 + sizeof(int);
    private const int TokenBytes = LinkBytes + HMACSHA256.HashSizeInBytes;

    private static readonly int TokenLength = Base64Url.GetEncodedLength(TokenBytes);

    private readonly byte[] _key = Convert.FromBase64String(options.Value.InvitationKey);

    public string TokenOf(InvitationLink link)
    {
        Span<byte> token = stackalloc byte[TokenBytes];
        link.InvitationId.Value.TryWriteBytes(token, bigEndian: true, out _);
        BinaryPrimitives.WriteInt32BigEndian(token[16..], link.Number);
        Sign(token[..LinkBytes], token[LinkBytes..]);
        return Base64Url.EncodeToString(token);
    }

    public InvitationLink? Read(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        Span<byte> bytes = stackalloc byte[TokenBytes];
        if (token.Length != TokenLength)
            return null;

        // The one that only says whether it could: the others throw when the text is not in that alphabet.
        var read = Base64Url.DecodeFromChars(token, bytes, out _, out var written);
        if (read is not OperationStatus.Done || written != TokenBytes)
            return null;

        Span<byte> made = stackalloc byte[HMACSHA256.HashSizeInBytes];
        Sign(bytes[..LinkBytes], made);
        if (!CryptographicOperations.FixedTimeEquals(made, bytes[LinkBytes..]))
            return null;

        var invitation = new OwnerInvitationId(new Guid(bytes[..16], bigEndian: true));
        return new(invitation, BinaryPrimitives.ReadInt32BigEndian(bytes[16..LinkBytes]));
    }

    private void Sign(ReadOnlySpan<byte> link, Span<byte> signature)
    {
        // What it is for goes first: the key signs nothing else that could pass for a link.
        var purpose = "owner-invitation:"u8;
        Span<byte> signed = stackalloc byte[purpose.Length + LinkBytes];
        purpose.CopyTo(signed);
        link.CopyTo(signed[purpose.Length..]);
        HMACSHA256.HashData(_key, signed, signature);
    }
}
