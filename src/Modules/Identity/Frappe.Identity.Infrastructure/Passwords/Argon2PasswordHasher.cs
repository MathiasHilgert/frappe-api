using System.Globalization;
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
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    // Before this is raised: an address with no account is checked with this cost, and one with an older hash with the
    // cost of that hash. The two would take different times, which tells them apart until every hash is renewed.
    private static readonly Cost Today = new(MemoryKib: 19 * 1024, Passes: 2);

    // What an address with no account is checked against: nobody's password, with today's cost.
    private static readonly PasswordHash Nobody = Make(Convert.ToHexString(RandomNumberGenerator.GetBytes(HashBytes)));

    // Each one takes a whole processor and its memory: more at once would only make all of them slower, until there is
    // no memory left.
    private static readonly SemaphoreSlim Turns = new(Environment.ProcessorCount);

    public Task<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        return InTurnAsync(() => Make(password.Value), cancellationToken);
    }

    public Task<PasswordVerdict> VerifyAsync(
        PasswordHash? hash,
        TypedPassword typed,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(typed);
        return InTurnAsync(() => Verify(hash, typed.Value), cancellationToken);
    }

    private static async Task<T> InTurnAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        await Turns.WaitAsync(cancellationToken);
        try
        {
            return work();
        }
        finally
        {
            Turns.Release();
        }
    }

    private static PasswordVerdict Verify(PasswordHash? hash, string typed)
    {
        // $argon2id$v=19$m=19456,t=2,p=1$salt$hash
        var parts = (hash ?? Nobody).Value.Split('$');
        var cost = Cost.Read(parts[3]);
        var expected = Bytes(parts[5]);
        var actual = cost.Derive(typed, Bytes(parts[4]), expected.Length);
        if (!CryptographicOperations.FixedTimeEquals(actual, expected) || hash is null)
            return new(IsRight: false);

        return new(IsRight: true, cost == Today ? null : Make(typed));
    }

    private static PasswordHash Make(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        return new($"$argon2id$v=19${Today}${Text(salt)}${Text(Today.Derive(password, salt, HashBytes))}");
    }

    private static string Text(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=');

    private static byte[] Bytes(string text) => Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='));

    /// <summary>What a try costs. Whoever steals the hashes pays it for every password they try.</summary>
    private sealed record Cost(int MemoryKib, int Passes)
    {
        public static Cost Read(string text)
        {
            var values = text.Split(',')
                .Select(part => int.Parse(part.AsSpan(2), CultureInfo.InvariantCulture))
                .ToArray();
            return new(values[0], values[1]);
        }

        public byte[] Derive(string password, byte[] salt, int length) =>
            PasswordBasedKeyDerivationAlgorithm
                .Argon2id(
                    new Argon2Parameters
                    {
                        DegreeOfParallelism = 1,
                        MemorySize = MemoryKib,
                        NumberOfPasses = Passes,
                    }
                )
                .DeriveBytes(Encoding.UTF8.GetBytes(password), salt, length);

        public override string ToString() =>
            string.Create(CultureInfo.InvariantCulture, $"m={MemoryKib},t={Passes},p=1");
    }
}
