using System.Net;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>Where a branch is, who sees it and how the public reaches it.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class PlaceTests(BranchesApp app)
{
    private const string Cordoba = "AR-14014010";

    [Test]
    public async Task FirstAddress_IsKeptEncrypted_AndNoLongerMissing()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var set = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras());
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(read.Line("missing")).IsEqualTo("hours");
        await Assert
            .That(read.GetProperty("address").GetRawText())
            .IsEqualTo(
                """{"street":"Honduras","number":"5500","postalCode":"C1414","unit":null,"floor":null,"insideOf":null,"point":{"latitude":-34.5836,"longitude":-58.4327},"foundBy":"search"}"""
            );
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT address FROM branches.branches WHERE id = '{branch.Id()}'"
                )
            )
            .DoesNotContain("Honduras");
    }

    /// <summary>The words that say where it is stay out of the audit, which only tells that they changed.</summary>
    [Test]
    public async Task AuditOfAnAddress_SaysThatItChanged_AndNotWhatItWas()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras());
        set.EnsureSuccessStatusCode();

        var kept = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(fields::text, ' ') FROM platform.audit_targets WHERE id = '{branch.Id()}'"
        );

        await Assert.That(kept).Contains("address").And.DoesNotContain("Honduras").And.DoesNotContain("5836");
    }

    [Test]
    public async Task AddressInAnotherProvince_TakesItsCityAndItsZone()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var set = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            Honduras("ar-14014010", -31.42, -64.19)
        );
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(read.GetProperty("locality").Text("code")).IsEqualTo(Cordoba);
        await Assert.That(read.GetProperty("schedule").Text("timeZone")).IsEqualTo("America/Argentina/Cordoba");
    }

    /// <summary>Córdoba is 646 kilometres away from Buenos Aires.</summary>
    [Test]
    public async Task PointFarFromTheCity_IsToldWithItsDistance_AndKeptWhenItIsConfirmed()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var told = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            Honduras(latitude: -31.42, longitude: -64.19)
        );
        using var confirmed = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            Honduras(latitude: -31.42, longitude: -64.19, confirmsDistance: true)
        );

        await Assert.That(told.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await told.ProblemAsync()).Contains("branches.branch.point_is_far").And.Contains("64");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task AddressThatIsNotOne_IsToldFieldByField()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            new
            {
                locality = "?",
                street = string.Empty,
                number = "a\nb",
                floor = new string('9', 21),
                point = new { latitude = 91, longitude = 0 },
                foundBy = "byHand",
            }
        );
        using var nowhere = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras("AR-99999999"));

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        foreach (var field in new[] { "locality", "street", "number", "floor", "point" })
            await Assert.That(await refused.ProblemAsync()).Contains($"\"field\":\"{field}\"");

        await Assert.That(await nowhere.ProblemAsync()).Contains("branches.locality.unknown");
    }

    /// <summary>Read as one that was written, it would be kept without the point that the search says.</summary>
    [Test]
    public async Task AddressFoundInTwoWaysAtOnce_IsRefused()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            new
            {
                locality = BranchSteps.BuenosAires,
                street = "Honduras",
                number = "5500",
                foundBy = "search, byHand",
            }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await refused.ProblemAsync())
            .Contains("branches.address.source_unknown")
            .And.Contains("\"field\":\"foundBy\"");
    }

    /// <summary>Half a point would be one in the sea, off the coast of Africa.</summary>
    [Test]
    [Arguments("""{"locality":"AR-02000010","street":"a","number":"1","foundBy":"search","point":{}}""")]
    [Arguments("""{"locality":"AR-02000010","street":"a","number":"1","foundBy":"search"}""")]
    [Arguments(
        """{"locality":"AR-02000010","street":"a","number":"1","foundBy":"search","point":{"latitude":-34.5}}"""
    )]
    [Arguments("""{"locality":"AR-02000010","street":"a","number":"1"}""")]
    public async Task AddressThatIsNotWhole_IsNotFilledIn(string body)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            JsonSerializer.Deserialize<JsonElement>(body)
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task FoodTruck_HasNoAddress()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync(type: "food_truck");

        using var refused = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras());

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.address.has_stops");
    }

    /// <summary>
    /// The schedule changes with the branch and has a version of its own: the one that is sent is of the branch, which
    /// was edited more times.
    /// </summary>
    [Test]
    public async Task BranchInService_MovesWithThePassword_AndItsZoneChangesTheNextDay()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await client.NewAsync();
        await app.LaunchAsync(branch.Id());
        using var edited = await client.EditAsync(branch, new { name = "Palermo Viejo" });
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        using var first = await client.ActAsync(HttpMethod.Put, read, "address", Honduras());
        using var unproven = await client.ActAsync(
            HttpMethod.Post,
            read,
            "relocation",
            Honduras(Cordoba, -31.42, -64.19)
        );
        using var stale = await proven.ActAsync(
            HttpMethod.Post,
            branch,
            "relocation",
            Honduras(Cordoba, -31.42, -64.19)
        );
        using var moved = await proven.ActAsync(HttpMethod.Post, read, "relocation", Honduras(Cordoba, -31.42, -64.19));
        var after = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(await first.ProblemAsync()).Contains("branches.branch.in_service");
        await Assert.That(await unproven.ProblemAsync()).Contains("platform.request.reauthentication_required");
        await Assert.That(stale.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(moved.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.GetProperty("locality").Text("code")).IsEqualTo(Cordoba);
        await Assert
            .That(await ZonesAsync(branch.Id()))
            .IsEqualTo("America/Argentina/Buenos_Aires America/Argentina/Cordoba");
    }

    /// <summary>
    /// Whoever took a session does not move a branch by its map: what is further than a correction asks for the
    /// password.
    /// </summary>
    [Test]
    public async Task PointOfABranch_IsCorrectedWithoutThePassword_AndNotTakenFar()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        var none = await CorrectAsync(-34.5836);
        using var moved = await proven.ActAsync(HttpMethod.Post, await ReadAsync(), "relocation", Honduras());
        moved.EnsureSuccessStatusCode();

        var near = await CorrectAsync(-34.5850);
        var (step, further) = (await CorrectAsync(-34.5870), await CorrectAsync(-31.42));
        using var emptied = await client.EditAsync(await ReadAsync(), new { point = (object?)null });

        await Assert.That(none).Contains("branches.branch.point_is_another_place");
        await Assert.That(near).IsEmpty();
        await Assert.That(step).Contains("branches.branch.point_is_another_place");
        await Assert.That(further).Contains("branches.branch.point_is_another_place");
        await Assert.That(await emptied.ProblemAsync()).Contains("branches.point.invalid");
        await Assert
            .That((await ReadAsync()).GetProperty("address").GetProperty("point").GetProperty("latitude").GetDouble())
            .IsEqualTo(-34.585);

        async Task<JsonElement> ReadAsync() => await client.JsonAsync($"branches/{branch.Id()}");

        async Task<string> CorrectAsync(double latitude)
        {
            using var edited = await client.EditAsync(
                await ReadAsync(),
                new { point = new { latitude, longitude = -58.4327 } }
            );
            return await edited.ProblemAsync();
        }
    }

    /// <summary>The branch was edited once, so its schedule is at the version that is old for it.</summary>
    [Test]
    public async Task OldVersionOfABranch_IsRefused_ThoughItIsTheOneOfItsSchedule()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras());
        set.EnsureSuccessStatusCode();

        using var again = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras());

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
    }

    /// <summary>Geo corrected the zone of a city: the same address is sent again, and only the hours change.</summary>
    [Test]
    public async Task ZoneThatIsAllThatChanges_IsTaken_WithTheVersionOfTheBranch()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras());
        set.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.day_rules SET time_zone = 'America/Argentina/Ushuaia' WHERE schedule_id = '{branch.Id()}'"
        );

        using var again = await client.ActAsync(
            HttpMethod.Put,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "address",
            Honduras()
        );

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await ZonesAsync(branch.Id())).IsEqualTo("America/Argentina/Buenos_Aires");
    }

    /// <summary>What it inherits is part of what is read, and changes without the branch.</summary>
    [Test]
    public async Task TagOfABranch_ChangesWithTheContactOfItsBusiness()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        var before = await TagAsync();

        var facts = app.Businesses.Of(business);
        app.Businesses.Say(business, facts with { Contact = facts.Contact with { Phone = "+5491155551111" } });

        await Assert.That(await TagAsync()).IsNotEqualTo(before);

        async Task<string> TagAsync()
        {
            using var read = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));
            return read.Headers.ETag!.Tag;
        }
    }

    /// <summary>It depends on nothing that was read, and it may be somebody's home.</summary>
    [Test]
    public async Task HidingAnAddress_NeverFails_BecauseSomebodyEditsTheBranch()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET is_address_public = true WHERE id = '{branch.Id()}'"
        );

        for (var round = 0; round < 15; round++)
        {
            var read = await client.JsonAsync($"branches/{branch.Id()}");
            var answers = await Task.WhenAll(
                client.EditAsync(read, new { name = $"Palermo {round}" }),
                client.DeleteAsync(BranchSteps.At($"branches/{branch.Id()}/address-publication"))
            );
            using var edited = answers[0];
            using var hidden = answers[1];

            await Assert.That(hidden.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
            await app.ExecuteAsOwnerAsync(
                $"UPDATE branches.branches SET is_address_public = true WHERE id = '{branch.Id()}'"
            );
        }
    }

    /// <summary>Nobody confirms the distance of a place it cannot be put in.</summary>
    [Test]
    public async Task BranchInService_IsToldSo_BeforeItsDistance()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        await app.LaunchAsync(branch.Id());

        using var refused = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            Honduras(latitude: -31.42, longitude: -64.19)
        );

        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.in_service");
    }

    /// <summary>It is in preparation again, and what it sold before is of the days it was of.</summary>
    [Test]
    public async Task BranchThatIsBackInPreparation_KeepsTheZoneOfTheDaysItWorked()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET first_launched_at = now() - interval '1 year' WHERE id = '{branch.Id()}'"
        );
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.day_rules SET from_day = from_day - 365 WHERE schedule_id = '{branch.Id()}'"
        );

        using var set = await client.ActAsync(HttpMethod.Put, branch, "address", Honduras(Cordoba, -31.42, -64.19));

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(await ZonesAsync(branch.Id()))
            .IsEqualTo("America/Argentina/Buenos_Aires America/Argentina/Cordoba");
    }

    [Test]
    public async Task HiddenAddress_IsPublishedWithThePassword_AndHiddenWithoutIt()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await client.NewAsync(type: "delivery_kitchen");

        using var unproven = await client.ActAsync(HttpMethod.Post, branch, "address-publication");
        using var published = await proven.ActAsync(HttpMethod.Post, branch, "address-publication");
        var shown = await client.JsonAsync($"branches/{branch.Id()}");
        using var hidden = await client.DeleteAsync(BranchSteps.At($"branches/{branch.Id()}/address-publication"));
        var after = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(unproven.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(shown.GetProperty("isAddressPublic").GetBoolean()).IsTrue();
        await Assert.That(hidden.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.GetProperty("isAddressPublic").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Contact_IsInheritedFieldByField_AndSaysWhich()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var edited = await client.EditAsync(
            branch,
            new
            {
                contact = new { email = "palermo@laesquina.com", instagram = "@laesquina.palermo" },
                neighbourhood = "Palermo Soho",
            }
        );
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        using var emptied = await client.EditAsync(read, new { contact = (object?)null });
        var after = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(Piece(read, "phone")).IsEqualTo(("+5491155550000", true));
        await Assert.That(Piece(read, "email")).IsEqualTo(("palermo@laesquina.com", false));
        await Assert.That(Piece(read, "instagram")).IsEqualTo(("laesquina.palermo", false));
        await Assert.That(read.GetProperty("contact").GetProperty("x").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(read.Text("neighbourhood")).IsEqualTo("Palermo Soho");
        await Assert.That(after.GetProperty("contact").GetProperty("email").ValueKind).IsEqualTo(JsonValueKind.Null);

        static (string Value, bool IsInherited) Piece(JsonElement branch, string name)
        {
            var piece = branch.GetProperty("contact").GetProperty(name);
            return (piece.Text("value"), piece.GetProperty("isInherited").GetBoolean());
        }
    }

    /// <summary>
    /// What its business takes away leaves it working; what is taken away in the branch itself is refused.
    /// </summary>
    [Test]
    public async Task LastContactOfABranchInService_IsNotTakenAway_ButByItsBusiness()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var own = await client.EditAsync(branch, new { contact = new { phone = "+5491155550009" } });
        own.EnsureSuccessStatusCode();
        await app.LaunchAsync(branch.Id());
        Unreached(business);

        using var refused = await client.EditAsync(await ReadAsync(), new { contact = new { phone = (string?)null } });
        await app.ExecuteAsOwnerAsync($"UPDATE branches.branches SET phone = NULL WHERE id = '{branch.Id()}'");
        using var renamed = await client.EditAsync(
            await ReadAsync(),
            new { name = "Otra", contact = new { x = "laesquina" } }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.required_in_service");
        await Assert.That(renamed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await ReadAsync()).Line("missing")).Contains("contact");

        async Task<JsonElement> ReadAsync() => await client.JsonAsync($"branches/{branch.Id()}");
    }

    /// <summary>Its owner wrote it, and there is no Villa Crespo in Córdoba.</summary>
    [Test]
    [Arguments(BranchSteps.BuenosAires, "Villa Crespo")]
    [Arguments("AR-14014010", null)]
    public async Task NeighbourhoodOfABranch_IsOfItsCity(string locality, string? expected)
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        using var edited = await client.EditAsync(branch, new { neighbourhood = "Villa Crespo" });
        edited.EnsureSuccessStatusCode();

        using var moved = await client.ActAsync(
            HttpMethod.Post,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "relocation",
            new
            {
                locality,
                street = "Colón",
                number = "100",
                foundBy = "byHand",
            }
        );
        moved.EnsureSuccessStatusCode();

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        await Assert.That(read.GetProperty("neighbourhood").GetString()).IsEqualTo(expected);
    }

    private static object Honduras(
        string locality = BranchSteps.BuenosAires,
        double latitude = -34.5836,
        double longitude = -58.4327,
        bool confirmsDistance = false
    ) =>
        new
        {
            locality,
            street = " Honduras ",
            number = "5500",
            postalCode = "C1414",
            point = new { latitude, longitude },
            foundBy = "search",
            confirmsDistance,
        };

    private Task<string?> ZonesAsync(Guid branch) =>
        app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(time_zone, ' ' ORDER BY from_day) FROM branches.day_rules WHERE schedule_id = '{branch}'"
        );

    private void Unreached(TenantId business) =>
        app.Businesses.Say(
            business,
            app.Businesses.Of(business) with
            {
                Contact = new(null, null, null, null, null, null, null, null),
            }
        );
}
