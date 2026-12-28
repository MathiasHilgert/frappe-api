using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Audit.IntegrationTests.Entries;

/// <summary>A member of a tenant who works with widgets and reads its audit, over HTTP.</summary>
internal sealed class Reader(HttpClient client) : IDisposable
{
    public const string View = "audit.entry.view";
    public const string ViewChanges = "audit.entry.view_changes";
    public const string ViewAccess = "audit.entry.view_access";
    public const string ViewWidgets = "widgets.widget.view";

    private const string Android = "Mozilla/5.0 (Linux; Android 16) Chrome/143.0.0.0 Mobile Safari/537.36";

    private static readonly string[] Works = ["widgets.widget.assemble", "widgets.widget.archive"];

    /// <summary>What lets somebody see the whole audit of what is done to widgets.</summary>
    public static string[] Everything { get; } = [View, ViewChanges, ViewAccess, ViewWidgets];

    public HttpClient Client => client;

    /// <summary>Somebody who can change widgets, and besides that has only the permissions given.</summary>
    public static Reader Of(AuditApp app, TenantId tenant, string[] permissions, string subject = "ana")
    {
        var client = app.Http(
            new()
            {
                Subject = subject,
                Name = subject.ToUpperInvariant(),
                Memberships = [tenant],
                Permissions = [.. Works, .. permissions],
            },
            tenant
        );
        client.DefaultRequestHeaders.Add(ConnectsFrom.Header, "203.0.113.7");
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
        return new(client);
    }

    public async Task<Guid> AssembleAsync(string name = "Blue")
    {
        var body = new { name, parts = new[] { new { name = "Bolt", quantity = 4 } } };
        using var made = await client.PostOnceAsync("widgets", body);
        made.EnsureSuccessStatusCode();
        return await made.Content.ReadFromJsonAsync<Guid>();
    }

    public Task<HttpResponseMessage> ArchiveAsync(Guid widget) =>
        client.PostAsync(new Uri($"widgets/{widget}/archival", UriKind.Relative), content: null);

    public async Task<Guid> ArchivedAsync(string name = "Blue")
    {
        var widget = await AssembleAsync(name);
        using var archived = await ArchiveAsync(widget);
        archived.EnsureSuccessStatusCode();
        return widget;
    }

    public Task<HttpResponseMessage> AskAsync(string query = "") =>
        client.GetAsync(new Uri($"audit-entries{query}", UriKind.Relative));

    public async Task<JsonElement> PageAsync(string query = "")
    {
        using var answer = await AskAsync(query);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
        return answer.IsSuccessStatusCode
            ? body
            : throw new InvalidOperationException($"The audit answered {answer.StatusCode}: {body}");
    }

    public async Task<IReadOnlyList<JsonElement>> ListAsync(string query = "") =>
        [.. (await PageAsync(query)).GetProperty("items").EnumerateArray()];

    /// <summary>The codes of the actions of a list, in its order.</summary>
    public async Task<string[]> ActionsAsync(string query = "") =>
        [.. (await ListAsync(query)).Select(entry => entry.GetProperty("action").GetProperty("code").GetString()!)];

    public void Dispose() => client.Dispose();
}
