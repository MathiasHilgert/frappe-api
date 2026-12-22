using System.Security.Cryptography;
using System.Text;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using NSec.Cryptography;

namespace Frappe.Identity.Infrastructure.Passwords;

/// <summary>
/// Argon2id with the least OWASP asks for: 19 MiB, two passes, one lane. The parameters are kept with each hash, in the
/// text form every implementation reads, so they can grow without losing the hashes made before.
/// </summary>
internal sealed class Argon2PasswordHasher : IPasswordHasher
{
    private const int MemoryKib = 19 * 1024;
    private const int Passes = 2;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    private static readonly PasswordBasedKeyDerivationAlgorithm Argon2 = PasswordBasedKeyDerivationAlgorithm.Argon2id(
        new Argon2Parameters
        {
            DegreeOfParallelism = 1,
            MemorySize = MemoryKib,
            NumberOfPasses = Passes,
        }
    );

    // Each one takes a whole processor and its memory: more at once would only make all of them slower, until there is
    // no memory left.
    private static readonly SemaphoreSlim Turns = new(Environment.ProcessorCount);

    public async Task<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        await Turns.WaitAsync(cancellationToken);
        try
        {
            return Hash(password);
        }
        finally
        {
            Turns.Release();
        }
    }

    private static PasswordHash Hash(NewPassword password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Argon2.DeriveBytes(Encoding.UTF8.GetBytes(password.Value), salt, HashBytes);
        return new($"$argon2id$v=19$m={MemoryKib},t={Passes},p=1${Text(salt)}${Text(hash)}");
    }

    private static string Text(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=');
}
