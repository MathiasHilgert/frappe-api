using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Frappe.Platform.Testing;

/// <summary>Reads the inbox every email of the session ends up in.</summary>
public sealed class Mailbox : IDisposable
{
    private readonly HttpClient _client;

    [SuppressMessage(
        "ApiDesign",
        "RS0030:Do not use banned APIs",
        Justification = "The test reads a local container's API; there is no host to take a client from."
    )]
    internal Mailbox(Uri address) => _client = new HttpClient { BaseAddress = address };

    /// <summary>Everything delivered to an address, newest first.</summary>
    public async Task<IReadOnlyList<DeliveredEmail>> ReadAsync(string recipient)
    {
        var query = Uri.EscapeDataString($"to:\"{recipient}\"");
        using var found = await GetAsync($"api/v1/search?query={query}");
        List<DeliveredEmail> emails = [];
        foreach (var message in found.RootElement.GetProperty("messages").EnumerateArray())
        {
            using var email = await GetAsync($"api/v1/message/{message.GetProperty("ID").GetString()}");
            emails.Add(
                new(
                    email.RootElement.GetProperty("From").GetProperty("Address").GetString()!,
                    email.RootElement.GetProperty("Subject").GetString()!,
                    email.RootElement.GetProperty("Text").GetString()!.ReplaceLineEndings("\n").Trim()
                )
                {
                    Html = email.RootElement.GetProperty("HTML").GetString()!,
                    Images =
                    [
                        .. email
                            .RootElement.GetProperty("Inline")
                            .EnumerateArray()
                            .Select(image => image.GetProperty("ContentID").GetString()!),
                    ],
                }
            );
        }

        return emails;
    }

    public void Dispose() => _client.Dispose();

    private async Task<JsonDocument> GetAsync(string path) =>
        JsonDocument.Parse(await _client.GetStringAsync(new Uri(path, UriKind.Relative)));
}
