using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests;

/// <summary>What an owner does with the branches of a business, over HTTP.</summary>
internal static class BranchSteps
{
    /// <summary>The city of Buenos Aires.</summary>
    public const string BuenosAires = "AR-02000010";

    private static readonly string[] Everything =
    [
        "branches.branch.view",
        "branches.branch.edit",
        "branches.branch.create",
        "branches.branch.relocate",
    ];

    public static Uri At(string path) => new(path, UriKind.Relative);

    /// <summary>An owner: they may do everything.</summary>
    public static HttpClient Owner(this BranchesApp app, TenantId business) => app.HttpFor(business, Everything);

    /// <summary>The same one, who has just proved again who they are.</summary>
    public static HttpClient ProvenOwner(this BranchesApp app, TenantId business) =>
        app.Http(
            new TestSession
            {
                Memberships = [business],
                Permissions = Everything,
                ProvenAt = TimeProvider.System.GetUtcNow(),
            },
            business
        );

    public static Task<HttpResponseMessage> CreateAsync(
        this HttpClient client,
        string name = "Palermo",
        string type = "dining_room",
        string locality = BuenosAires
    ) =>
        client.PostOnceAsync(
            "branches",
            new
            {
                name,
                type,
                locality,
            }
        );

    /// <summary>A branch in preparation, as its creation answered it.</summary>
    public static async Task<JsonElement> NewAsync(
        this HttpClient client,
        string name = "Palermo",
        string type = "dining_room"
    )
    {
        using var created = await client.CreateAsync(name, type);
        created.EnsureSuccessStatusCode();
        return await created.JsonAsync();
    }

    public static Task<HttpResponseMessage> EditAsync(this HttpClient client, JsonElement branch, object changes) =>
        client.ChangeAsync(HttpMethod.Patch, branch, changes);

    /// <summary>Changes a branch as somebody who has just read it that way.</summary>
    public static Task<HttpResponseMessage> ChangeAsync(
        this HttpClient client,
        HttpMethod method,
        JsonElement branch,
        object? body = null,
        long? version = null
    ) => client.ActAsync(method, branch, path: null, body, version);

    /// <summary>Does something with a branch: <c>address</c>, <c>relocation</c>.</summary>
    public static async Task<HttpResponseMessage> ActAsync(
        this HttpClient client,
        HttpMethod method,
        JsonElement branch,
        string? path,
        object? body = null,
        long? version = null
    )
    {
        using HttpRequestMessage request = new(
            method,
            At(path is null ? $"branches/{branch.Id()}" : $"branches/{branch.Id()}/{path}")
        );
        request.Headers.TryAddWithoutValidation(
            "If-Match",
            $"\"{version ?? branch.GetProperty("version").GetInt64()}\""
        );
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType());

        return await client.SendAsync(request);
    }

    /// <summary>What a later act does: here it is brought there by hand.</summary>
    public static Task LaunchAsync(this BranchesApp app, Guid branch) =>
        app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET launched_at = now(), first_launched_at = now() WHERE id = '{branch}'"
        );

    /// <inheritdoc cref="LaunchAsync"/>
    public static Task CloseForGoodAsync(this BranchesApp app, Guid branch) =>
        app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.branches
            SET launched_at = now(), first_launched_at = now(), closed_for_good_at = now(), closing_reason = 'sold'
            WHERE id = '{branch}'
            """
        );

    public static Guid Id(this JsonElement branch) => branch.GetProperty("id").GetGuid();

    public static string Text(this JsonElement element, string property) => element.GetProperty(property).GetString()!;

    /// <summary>The values of a list, in a line.</summary>
    public static string Line(this JsonElement element, string property) =>
        string.Join(' ', element.GetProperty(property).EnumerateArray().Select(value => value.GetString()));

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<JsonElement> JsonAsync(this HttpClient client, string path)
    {
        using var response = await client.GetAsync(At(path));
        response.EnsureSuccessStatusCode();
        return await response.JsonAsync();
    }

    /// <summary>What went wrong: its code, or the codes of each field.</summary>
    public static async Task<string> ProblemAsync(this HttpResponseMessage response) =>
        await response.Content.ReadAsStringAsync();
}
