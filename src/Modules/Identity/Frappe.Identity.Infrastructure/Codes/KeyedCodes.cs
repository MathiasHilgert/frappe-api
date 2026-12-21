using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Registrations;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure.Codes;

/// <summary>Six digits of an HMAC-SHA256 of the purpose, the request and the number.</summary>
internal sealed class KeyedCodes(IOptions<IdentityOptions> options) : ICodes
{
    private const ulong Codes = 1_000_000;

    private readonly byte[] _key = Convert.FromBase64String(options.Value.CodeKey);

    public OneTimeCode Of(RegistrationId registration, int number) =>
        Of(CodePurpose.Registration, registration.Value, number);

    public OneTimeCode Of(PasswordResetId reset, int number) => Of(CodePurpose.PasswordReset, reset.Value, number);

    public OneTimeCode Of(EmailChangeId change, int number) => Of(CodePurpose.EmailChange, change.Value, number);

    private OneTimeCode Of(CodePurpose purpose, Guid requestId, int number)
    {
        // Every part has a fixed length, so no two requests are ever written the same.
        Span<byte> request = stackalloc byte[sizeof(int) + 16 + sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(request, (int)purpose);
        requestId.TryWriteBytes(request[sizeof(int)..], bigEndian: true, out _);
        BinaryPrimitives.WriteInt32BigEndian(request[(sizeof(int) + 16)..], number);

        // The remainder of 64 bits by a million favours no code by more than one part in ten million million.
        Span<byte> hash = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(_key, request, hash);
        var digits = BinaryPrimitives.ReadUInt64BigEndian(hash) % Codes;
        return OneTimeCode.Create(digits.ToString("D6", CultureInfo.InvariantCulture)).Value;
    }
}
