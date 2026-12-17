using System.Buffers;
using System.Buffers.Text;

namespace Frappe.Platform.Application.Abstractions.Paging;

/// <summary>A cursor is the id of the last item a client has seen, opaque on the wire.</summary>
public static class Cursor
{
    public static string Encode(Guid id) => Base64Url.EncodeToString(id.ToByteArray(bigEndian: true));

    public static bool TryDecode(string? cursor, out Guid id)
    {
        id = Guid.Empty;
        Span<byte> bytes = stackalloc byte[16];
        // TryDecodeFromChars throws on a character outside the alphabet, so the status is read instead.
        if (
            cursor is not { Length: 22 }
            || Base64Url.DecodeFromChars(cursor, bytes, out _, out var written) != OperationStatus.Done
            || written != bytes.Length
        )
            return false;

        id = new Guid(bytes, bigEndian: true);
        return true;
    }
}
