using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Frappe.Identity.Application;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Dependencies;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure.Passwords;

/// <summary>
/// Asks Have I Been Pwned with the first five characters of a hash, which about a thousand leaked passwords share, and
/// looks for the rest here: the service never learns which one was asked for.
/// </summary>
internal sealed partial class LeakedPasswordsGateway(
    HttpClient client,
    IOptions<LeakedPasswordsOptions> options,
    ILogger<LeakedPasswordsGateway> logger
) : ILeakedPasswords
{
    private const int PrefixLength = 5;

    public async Task<bool> HasAsync(NewPassword password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        var hash = Hash(password);
        var found = await ReadAsync(hash[..PrefixLength], hash[PrefixLength..], cancellationToken);
        IdentityTelemetry.LeakChecked(answered: found is not null);
        return found ?? false;
    }

    [SuppressMessage(
        "Security",
        "CA5350:Do Not Use Weak Cryptographic Algorithms",
        Justification = "It is the hash the service lists its passwords by. Nothing is protected with it nor kept."
    )]
    private static string Hash(NewPassword password) =>
        Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password.Value)));

    // Each line is the rest of a hash and how many times it was seen. The ones seen no time are only there so that the
    // length of the answer tells nothing.
    private static bool IsLeaked(string line, string rest) =>
        line.Length > rest.Length + 1
        && line.StartsWith(rest, StringComparison.OrdinalIgnoreCase)
        && int.TryParse(line.AsSpan(rest.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var times)
        && times > 0;

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The service of leaked passwords did not answer ({Kind}): the password is accepted unchecked."
    )]
    private static partial void NotAnswered(ILogger logger, string kind);

    private async Task<bool?> ReadAsync(string prefix, string rest, CancellationToken cancellationToken)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(options.Value.Timeout);
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, $"range/{prefix}");
            request.RecordedAs("range/{prefix}");
            request.Headers.Add("Add-Padding", "true");
            request.Headers.UserAgent.ParseAdd("frappe-api");
            using var response = await client.SendAsync(request, limited.Token);
            response.EnsureSuccessStatusCode();
            var lines = await response.Content.ReadAsStringAsync(limited.Token);
            return lines.Split('\n', StringSplitOptions.TrimEntries).Any(line => IsLeaked(line, rest));
        }
#pragma warning disable CA1031 // Whatever stops the call (the network, the time, an open circuit) is the service not answering.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            NotAnswered(logger, failure.GetType().Name);
            return null;
        }
    }
}
