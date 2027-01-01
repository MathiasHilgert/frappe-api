using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Frappe.Businesses.Contracts.Events;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Branches.IntegrationTests;

/// <summary>What an owner does with the branches of a business, over HTTP.</summary>
internal static class BranchSteps
{
    /// <summary>The city of Buenos Aires.</summary>
    public const string BuenosAires = "AR-02000010";

    /// <summary>
    /// Of the messages of a business, the ones that are not the turn of a job: a job that any test runs leaves one to
    /// every business.
    /// </summary>
    public const string NoJob = "subject NOT LIKE '%._internal.job.%'";

    /// <summary>
    /// What tells of itself each branch that a test wrote by hand. There is no branch without it.
    /// </summary>
    public const string ProfilesOfTheRest = """
        INSERT INTO branches.branch_profiles
            (id, tenant_id, language, tags, created_at, created_by, modified_at, modified_by, version)
        SELECT id, tenant_id, 'es', '{}', now(), 'test', now(), 'test', 1
        FROM branches.branches WHERE id NOT IN (SELECT id FROM branches.branch_profiles);
        """;

    private static readonly string[] Everything =
    [
        "branches.branch.view",
        "branches.branch.edit",
        "branches.branch.create",
        "branches.branch.relocate",
        "branches.branch.close",
        "branches.schedule.edit",
        "branches.schedule.pause",
    ];

    public static IReadOnlyList<string> Days { get; } =
    ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];

    public static Uri At(string path) => new(path, UriKind.Relative);

    /// <summary>An owner: they may do everything.</summary>
    public static HttpClient Owner(this BranchesApp app, TenantId business) => app.As(business, Guid.CreateVersion7());

    /// <summary>A certain person, who is an owner and has just proved again who they are.</summary>
    public static HttpClient ProvenOwner(this BranchesApp app, TenantId business, Guid person) =>
        app.As(business, person, app.Services.GetRequiredService<TimeProvider>().GetUtcNow());

    /// <summary>The same one, who has just proved again who they are.</summary>
    public static HttpClient ProvenOwner(this BranchesApp app, TenantId business) =>
        app.ProvenOwner(business, Guid.CreateVersion7());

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

    /// <summary>Changes what it tells of itself, as somebody who has just read it that way: it has its own version.</summary>
    public static Task<HttpResponseMessage> EditProfileAsync(
        this HttpClient client,
        JsonElement branch,
        object changes
    ) =>
        client.ActAsync(
            HttpMethod.Patch,
            branch,
            "profile",
            changes,
            branch.GetProperty("profile").GetProperty("version").GetInt64()
        );

    /// <summary>Takes away one that a test does not look at any more: a business has a maximum of them.</summary>
    public static async Task DeleteNowAsync(this HttpClient client, JsonElement branch)
    {
        using var deleted = await client.ChangeAsync(HttpMethod.Delete, branch);
        deleted.EnsureSuccessStatusCode();
    }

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

    /// <summary>The hours of the design: from 9 to 13 and from 19 to 1, with delivery from 19 to 2.</summary>
    public static JsonObject Palermo()
    {
        JsonObject week = [];
        JsonObject delivery = [];
        foreach (var day in Days)
        {
            week[day] = Day("09:00-13:00", "19:00-01:00");
            delivery[day] = Day("19:00-02:00");
        }

        return new()
        {
            ["week"] = week,
            ["lastOrderMinutes"] = 30,
            ["services"] = new JsonObject
            {
                ["delivery"] = new JsonObject { ["week"] = delivery, ["lastOrderMinutes"] = 15 },
            },
        };
    }

    /// <summary>
    /// Gives a branch all it lacks to be put in service, and reads it again. Its contact is the one of its business.
    /// </summary>
    public static async Task<JsonElement> ReadyAsync(
        this HttpClient client,
        JsonElement branch,
        string locality = BuenosAires
    )
    {
        using var hours = await client.PutAsync(branch, "hours", Palermo());
        hours.EnsureSuccessStatusCode();
        using var address = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            new
            {
                locality,
                street = "Honduras",
                number = "5500",
                foundBy = "byHand",
            }
        );
        address.EnsureSuccessStatusCode();
        return await client.JsonAsync($"branches/{branch.Id()}");
    }

    public static JsonObject Day(params string[] shifts) => new() { ["kind"] = "shifts", ["shifts"] = Shifts(shifts) };

    public static JsonArray Shifts(params string[] shifts) =>
        [
            .. shifts.Select(shift =>
                (JsonNode)new JsonObject { ["from"] = shift.Split('-')[0], ["to"] = shift.Split('-')[1] }
            ),
        ];

    /// <summary>
    /// Changes the time of a branch as somebody who has just read it that way: its schedule has its own version.
    /// </summary>
    public static Task<HttpResponseMessage> PutAsync(
        this HttpClient client,
        JsonElement branch,
        string path,
        object body
    ) =>
        client.ActAsync(
            HttpMethod.Put,
            branch,
            path,
            body,
            branch.GetProperty("schedule").GetProperty("version").GetInt64()
        );

    /// <summary>Takes something away of the time of a branch, as somebody who has just read it that way.</summary>
    public static Task<HttpResponseMessage> ClearAsync(this HttpClient client, JsonElement branch, string path) =>
        client.ActAsync(
            HttpMethod.Delete,
            branch,
            path,
            body: null,
            branch.GetProperty("schedule").GetProperty("version").GetInt64()
        );

    /// <summary>The day of work it is in a branch that was read.</summary>
    public static DateOnly Today(this JsonElement branch) =>
        DateOnly.ParseExact(
            branch.GetProperty("opening").Text("businessDay"),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture
        );

    /// <summary>A branch in service, with the hours of the design.</summary>
    public static async Task<JsonElement> WorkingAsync(
        this HttpClient client,
        string name = "Palermo",
        string locality = BuenosAires
    )
    {
        var ready = await client.ReadyAsync(await client.NewAsync(name), locality);
        using var launched = await client.ActAsync(HttpMethod.Post, ready, "launch");
        launched.EnsureSuccessStatusCode();
        return await client.JsonAsync($"branches/{ready.Id()}");
    }

    /// <summary>Starts something, with a key of its own unless a test repeats one.</summary>
    public static Task<HttpResponseMessage> PostAsync(
        this HttpClient client,
        JsonElement branch,
        string path,
        object body,
        string? key = null
    ) => client.LoadAsync($"branches/{branch.Id()}/{path}", body, key);

    /// <summary>The same, of several branches at once.</summary>
    public static async Task<HttpResponseMessage> LoadAsync(
        this HttpClient client,
        string path,
        object body,
        string? key = null
    )
    {
        using HttpRequestMessage request = new(HttpMethod.Post, At(path)) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", key ?? Guid.CreateVersion7().ToString());
        return await client.SendAsync(request);
    }

    /// <summary>Businesses says that an owner changed what the business says of itself.</summary>
    public static Task PublishProfileChangedAsync(this BranchesApp app, TenantId business)
    {
        var now = TimeProvider.System.GetUtcNow();
        MessageEnvelope envelope = new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.businesses",
            Type = "frappe.businesses.business.profile_changed.v1",
            Time = now,
            TenantId = business,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };
        return app.Broker.PublishAsync(new ProfileChangedV1(business.Value, now), envelope);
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

    /// <summary>
    /// So many more like one that works, whose last day ended four days ago and nobody wrote down. What is encrypted is of
    /// its row alone, so they have none of it.
    /// </summary>
    public static Task EndedLikeAsync(this BranchesApp app, Guid branch, int many) =>
        app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.branches
            SELECT (jsonb_populate_record(one, jsonb_build_object('id', gen_random_uuid(), 'name', 'B' || n, 'folded_name', 'b' || n,
                'last_day', current_date - 4, 'closing_reason', 'sold',
                'address', NULL))).*
            FROM branches.branches AS one, generate_series(1, {many}) AS n WHERE one.id = '{branch}';
            INSERT INTO branches.schedules
            SELECT (jsonb_populate_record(one, jsonb_build_object('id', other.id))).*
            FROM branches.schedules AS one JOIN branches.branches AS other USING (tenant_id)
            WHERE one.id = '{branch}' AND other.id NOT IN (SELECT id FROM branches.schedules);
            INSERT INTO branches.day_rules
            SELECT (jsonb_populate_record(rule, jsonb_build_object('schedule_id', schedule.id))).*
            FROM branches.day_rules AS rule JOIN branches.schedules AS schedule USING (tenant_id)
            WHERE rule.schedule_id = '{branch}' AND schedule.id NOT IN (SELECT schedule_id FROM branches.day_rules);
            {ProfilesOfTheRest}
            """
        );

    public static Guid Id(this JsonElement branch) => branch.GetProperty("id").GetGuid();

    public static string Text(this JsonElement element, string property) => element.GetProperty(property).GetString()!;

    /// <summary>The values of a list, in a line.</summary>
    public static string Line(this JsonElement element, string property) =>
        string.Join(' ', element.GetProperty(property).EnumerateArray().Select(value => value.GetString()));

    /// <summary>The values of a property of each thing of a list, in a line.</summary>
    public static string Line(this JsonElement element, string property, string ofEach) =>
        string.Join(' ', element.GetProperty(property).EnumerateArray().Select(value => value.Text(ofEach)));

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

    private static HttpClient As(
        this BranchesApp app,
        TenantId business,
        Guid person,
        DateTimeOffset? provenAt = null
    ) =>
        app.Http(
            new TestSession
            {
                Subject = person.ToString(),
                Memberships = [business],
                Permissions = Everything,
                ProvenAt = provenAt,
            },
            business
        );
}
