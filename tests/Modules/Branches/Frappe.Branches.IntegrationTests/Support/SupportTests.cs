using System.Globalization;
using System.Net;
using System.Text.Json;
using Frappe.Branches.Infrastructure;
using Frappe.Businesses.Contracts;
using Frappe.Geo.Infrastructure;
using Frappe.Hosting.Defaults;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Modules;
using Frappe.Translations.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Branches.IntegrationTests.Support;

/// <summary>What whoever runs the platform sees of a branch, and the one thing it changes.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class SupportTests(BranchesApp app)
{
    /// <summary>The whole file, with what has it closed now, and nothing of where somebody lives nor how to call them.</summary>
    [Test]
    public async Task Branch_IsShownWhole_AndNobodyIsNamed()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        using var edited = await client.EditAsync(
            branch,
            new { contact = new { phone = "+5491155550009" }, neighbourhood = "Palermo Soho" }
        );
        edited.EnsureSuccessStatusCode();
        using var paused = await client.PostAsync(
            branch,
            "pauses",
            new
            {
                service = "all",
                restOfDay = true,
                reason = "works",
            }
        );
        paused.EnsureSuccessStatusCode();

        var (exit, lines) = await RunAsync(business, "show-branch", "--branch", $"{branch.Id()}");
        var shown = JsonSerializer.Deserialize<JsonElement>(lines.Single());

        await Assert.That(exit).IsEqualTo(0);
        await Assert
            .That(
                (
                    shown.Text("name"),
                    shown.Text("state"),
                    shown.Text("type"),
                    shown.GetProperty("isAddressPublic").GetBoolean()
                )
            )
            .IsEqualTo(("Palermo", "inService", "dining_room", true));
        var doors = shown.GetProperty("opening").GetProperty("branch");
        await Assert
            .That((doors.GetProperty("isOpen").GetBoolean(), doors.Text("decidedBy"), doors.Text("reason")))
            .IsEqualTo((false, "live", "works"));
        await Assert.That(shown.GetProperty("schedule").GetProperty("hours").ValueKind).IsEqualTo(JsonValueKind.Object);
        await Assert.That(shown.GetProperty("hasAddress").GetBoolean()).IsTrue();
        await Assert.That(shown.GetProperty("limit").GetInt32()).IsEqualTo(50);
        await Assert
            .That((shown.Text("currency"), shown.Text("language"), shown.Text("neighbourhood")))
            .IsEqualTo(("ARS", branch.Text("language"), "Palermo Soho"));
        await Assert.That(shown.GetProperty("tags").GetArrayLength()).IsEqualTo(0);
        await Assert.That(lines.Single()).DoesNotContain("Honduras").And.DoesNotContain("5550009");
    }

    /// <summary>What it is called and where it stops may be of a person, so a stop is told by its hours and its city.</summary>
    [Test]
    public async Task StopsOfAFoodTruck_AreShownWithoutTheirPlace()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var truck = await client.NewAsync("Camión", "food_truck");
        using var added = await client.PostAsync(
            truck,
            "stops",
            new
            {
                date = $"{truck.Today().AddDays(1):yyyy-MM-dd}",
                hours = new { from = "12:00", to = "15:00" },
                isPublic = false,
                place = new { name = "Casa de Juana", locality = BranchSteps.BuenosAires },
            }
        );
        added.EnsureSuccessStatusCode();

        var (_, lines) = await RunAsync(business, "show-branch", "--branch", $"{truck.Id()}");

        await Assert.That(lines.Single()).Contains("12:00").And.DoesNotContain("Juana");
    }

    /// <summary>A business may have many: its owners find which one support looked at, and not only that it looked.</summary>
    [Test]
    public async Task BranchThatSupportSaw_IsNamedInTheAudit()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var seen = await client.NewAsync("Uno");
        await client.NewAsync("Dos");

        var (exit, _) = await RunAsync(business, "show-branch", "--branch", $"{seen.Id()}");

        await Assert.That(exit).IsEqualTo(0);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"""
                    SELECT coalesce(string_agg(concat_ws(' ', target.type, target.id), ','), 'no entry')
                    FROM platform.audit_entries AS entry LEFT JOIN platform.audit_targets AS target ON target.entry_id = entry.id
                    WHERE entry.tenant_id = '{business}' AND entry.action LIKE '%show_branch'
                    """
                )
            )
            .IsEqualTo($"branches.branch {seen.Id()}");
    }

    [Test]
    [Arguments("show-branch", "--branch", "nobody")]
    [Arguments("show-branch", "--branch", "0199d2c4-0000-7000-8000-000000000000")]
    [Arguments("raise-branch-limit", "--limit", "49")]
    [Arguments("raise-branch-limit", "--limit", "501")]
    [Arguments("raise-branch-limit", "--limit", "many")]
    public async Task WhatMakesNoSense_IsRefused(string command, string option, string value)
    {
        var business = await app.NewTenantAsync();

        var (exit, lines) = await RunAsync(business, command, option, value);

        await Assert.That((exit, lines.Count)).IsEqualTo((1, 0));
    }

    [Test]
    public async Task BranchOfAnotherBusiness_IsNotShown()
    {
        using var stranger = app.Owner(await app.NewTenantAsync());
        var foreign = await stranger.NewAsync();

        var (exit, lines) = await RunAsync(await app.NewTenantAsync(), "show-branch", "--branch", $"{foreign.Id()}");

        await Assert.That((exit, lines.Count)).IsEqualTo((1, 0));
    }

    /// <summary>Up, and down again as far as the one of everybody: nobody loses a branch they have.</summary>
    [Test]
    public async Task Maximum_IsRaised_AndCorrected()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync("Uno");
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.branches (id, tenant_id, name, folded_name, type, offers, country, locality_code, is_address_public,
                currency, language, tags, created_at, created_by, modified_at, modified_by, version)
            SELECT gen_random_uuid(), tenant_id, 'B' || n, 'b' || n, type, offers, country, locality_code, is_address_public,
                currency, language, tags, created_at, created_by, modified_at, modified_by, version
            FROM branches.branches, generate_series(1, 49) AS n WHERE tenant_id = '{business}'
            """
        );

        using var refused = await client.CreateAsync("Una más");
        var raised = await RunAsync(business, "raise-branch-limit", "--limit", "51");
        using var admitted = await client.CreateAsync("Una más");
        using var full = await client.CreateAsync("Otra más");
        var one = (await admitted.JsonAsync()).GetProperty("id").GetGuid();
        var (_, lines) = await RunAsync(business, "show-branch", "--branch", $"{one}");
        var shown = JsonSerializer.Deserialize<JsonElement>(lines.Single());
        var back = await RunAsync(business, "raise-branch-limit", "--limit", "50");
        using var after = await client.CreateAsync("Otra más");

        await Assert.That((raised.Exit, back.Exit)).IsEqualTo((0, 0));
        await Assert
            .That((shown.GetProperty("limit").GetInt32(), shown.GetProperty("counted").GetInt32()))
            .IsEqualTo((51, 51));
        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.limit_reached");
        await Assert.That(admitted.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await full.ProblemAsync()).Contains("branches.branch.limit_reached").And.Contains("51");
        await Assert.That(await after.ProblemAsync()).Contains("branches.branch.limit_reached").And.Contains("50");
    }

    /// <summary>Runs one as Eva. Gives how the process ended and each line it showed.</summary>
    private async Task<(int Exit, IReadOnlyList<string> Lines)> RunAsync(
        TenantId business,
        string command,
        params string[] options
    )
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.AddFrappeDefaults(HostRole.Jobs);
        builder.AddModules([new BranchesModule(), new GeoModule(), new TranslationsModule()]);
        builder.Services.AddSingleton(app.Businesses);
        builder.Services.AddScoped<IBusinessesFacade, KnownBusinesses.Facade>();
        builder.Services.AddSingleton<IIdentityFacade>(app.People);
        builder.Services.AddSingleton(app.Services.GetRequiredService<ITenantDirectory>());
        using var host = builder.Build();
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        var exit = await OperatorCommands.RunAsync(
            host,
            [command, .. options, "--tenant", $"{business}", "--by", "Eva", "--reason", "Ana called on Monday"],
            CancellationToken.None,
            output
        );
        return (exit, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }
}
