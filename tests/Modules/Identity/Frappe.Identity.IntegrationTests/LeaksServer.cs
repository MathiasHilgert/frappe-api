using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Frappe.Identity.IntegrationTests;

/// <summary>The service of leaked passwords, with one that is in a leak and one that is about to be.</summary>
internal sealed class LeaksServer : HttpMessageHandler
{
    public const string Address = "https://leaks.test/";
    public const string Leaked = "contraseña filtrada";

    private static readonly ConcurrentDictionary<string, int> Later = new(StringComparer.Ordinal);

    /// <summary>A password that is in a leak from the second time somebody asks for it.</summary>
    public static string LeakedLater()
    {
        var password = $"por filtrarse {Guid.NewGuid():N}";
        Later[Hash(password)] = 0;
        return password;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var asked = request.RequestUri!.Segments[^1];
        return Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FoundOf(asked)) }
        );
    }

    private static string FoundOf(string asked)
    {
        var leaked = Hash(Leaked);
        if (IsOf(leaked, asked))
            return $"{leaked[5..]}:7";

        var later = Later.Keys.FirstOrDefault(hash => IsOf(hash, asked));
        return later is not null && Later.AddOrUpdate(later, 1, (_, times) => times + 1) > 1
            ? $"{later[5..]}:7"
            : string.Empty;
    }

    private static bool IsOf(string hash, string asked) => string.Equals(asked, hash[..5], StringComparison.Ordinal);

    private static string Hash(string password)
    {
#pragma warning disable CA5350 // It is the hash the real service lists its passwords by.
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
#pragma warning restore CA5350
    }
}
