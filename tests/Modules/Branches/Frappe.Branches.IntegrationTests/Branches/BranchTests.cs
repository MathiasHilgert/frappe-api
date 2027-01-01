using System.Net;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>A branch from its birth to its deletion, before it ever worked.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class BranchTests(BranchesApp app)
{
    private static readonly string[] DeliveryAndPickup = ["delivery", "pickup"];
    private static readonly string[] WifiAndPets = ["wifi", "pets_allowed"];
    private static readonly string[] WifiAndSauna = ["wifi", "sauna"];

    [Test]
    public async Task NewBranch_TakesWhatFollowsFromItsTypeAndItsCity_AndSaysWhatItLacks()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);

        using var created = await client.CreateAsync(" Palermo ");
        var branch = await created.JsonAsync();
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(created.Headers.Location!.ToString())
            .IsEqualTo($"/v1/businesses/{business.Value}/branches/{branch.Id()}");
        await Assert.That(branch.Text("name")).IsEqualTo("Palermo");
        await Assert.That(branch.Text("state")).IsEqualTo("inPreparation");
        await Assert.That(branch.Line("offers")).IsEqualTo("eatIn pickup");
        await Assert.That(branch.Text("country")).IsEqualTo("AR");
        await Assert.That(branch.GetProperty("schedule").Text("timeZone")).IsEqualTo("America/Argentina/Buenos_Aires");
        await Assert.That(branch.Text("currency")).IsEqualTo("ARS");
        await Assert.That(branch.GetProperty("profile").Text("language")).IsEqualTo("es-AR");
        await Assert.That(branch.GetProperty("locality").Text("code")).IsEqualTo(BranchSteps.BuenosAires);
        await Assert.That(branch.GetProperty("locality").Text("name")).IsNotEmpty();
        await Assert.That(branch.Line("missing")).IsEqualTo("address hours");
        await Assert
            .That(branch.Line("permissions"))
            .IsEqualTo(
                "branches.branch.close branches.branch.create branches.branch.edit branches.branch.relocate branches.branch.view branches.schedule.edit branches.schedule.pause"
            );

        // What is answered when it is created is what is read after.
        await Assert.That(read.GetRawText()).IsEqualTo(branch.GetRawText());
    }

    /// <summary>
    /// What is kept is the code that Geo has, however it was typed: the reads look for its name with it.
    /// </summary>
    [Test]
    public async Task CityTypedInAnotherCase_IsTheSameCity()
    {
        using var client = app.Owner(await app.NewTenantAsync());

        using var created = await client.CreateAsync(locality: "ar-02000010");
        var branch = await created.JsonAsync();

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var listed = (await client.JsonAsync("branches")).GetProperty("items").EnumerateArray().Single();
        await Assert.That(read.GetProperty("locality").Text("code")).IsEqualTo(BranchSteps.BuenosAires);
        await Assert.That(listed.GetProperty("locality").Text("code")).IsEqualTo(BranchSteps.BuenosAires);
    }

    /// <summary>What nobody can choose any more, or was added a moment ago, is read by whoever has it.</summary>
    [Test]
    public async Task TypeThatTheCacheDoesNotKnow_IsReadAllTheSame()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync(type: "food_truck");
        await app.ExecuteAsOwnerAsync(
            $$"""
            INSERT INTO branches.branch_types
            SELECT (jsonb_populate_record(type, '{"id": "just_added", "is_retired": true}')).*
            FROM branches.branch_types AS type WHERE id = 'food_truck'
            ON CONFLICT DO NOTHING;
            UPDATE branches.branches SET type = 'just_added' WHERE id = '{{branch.Id()}}';
            """
        );

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var listed = (await client.JsonAsync("branches")).GetProperty("items").EnumerateArray().Single();
        using var edited = await client.EditAsync(branch, new { type = "just_added", name = "Otra" });
        using var refused = await client.EditAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            new { type = "stand" }
        );

        await Assert.That((read.Text("type"), read.Line("missing"))).IsEqualTo(("just_added", "stops"));
        await Assert.That(listed.Line("missing")).IsEqualTo("stops");
        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.type.needs_conversion");
    }

    [Test]
    [Arguments("takeaway", "pickup", true, "address hours")]
    [Arguments("stand", "pickup", true, "address hours")]
    [Arguments("food_truck", "pickup", true, "stops")]
    [Arguments("delivery_kitchen", "delivery", false, "address hours")]
    [Arguments("other", "", true, "address hours offers")]
    public async Task EachType_ProposesItsOwn(string type, string offers, bool isAddressPublic, string missing)
    {
        using var client = app.Owner(await app.NewTenantAsync());

        var branch = await client.NewAsync(type: type);

        await Assert.That(branch.Line("offers")).IsEqualTo(offers);
        await Assert.That(branch.GetProperty("isAddressPublic").GetBoolean()).IsEqualTo(isAddressPublic);
        await Assert.That(branch.Line("missing")).IsEqualTo(missing);
    }

    [Test]
    public async Task BusinessThatNobodyReaches_LeavesItsBranchesWithoutAContact()
    {
        var business = await app.NewTenantAsync();
        BusinessSays(business, facts =>
            facts with
            {
                Contact = new(null, null, null, "https://laesquina.com", null, null, null, null),
            }
        );
        using var client = app.Owner(business);

        await Assert.That((await client.NewAsync()).Line("missing")).IsEqualTo("address hours contact");
    }

    [Test]
    public async Task Creation_ThatNamesWhatThereIsNot_TellsItAllAtOnce()
    {
        using var client = app.Owner(await app.NewTenantAsync());

        using var refused = await client.CreateAsync(type: "castle", locality: "AR-99999999");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await refused.ProblemAsync())
            .Contains("branches.type.unknown")
            .And.Contains("branches.locality.unknown");
    }

    /// <summary>A double click is one request that is sent twice.</summary>
    [Test]
    public async Task SameRequestAgain_IsAnsweredTheSame_AndMakesOne()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var key = Guid.CreateVersion7().ToString("D");

        using var first = await SendAsync();
        using var second = await SendAsync();

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That((await second.JsonAsync()).Id()).IsEqualTo((await first.JsonAsync()).Id());
        await Assert.That((await client.JsonAsync("branches")).GetProperty("items").GetArrayLength()).IsEqualTo(1);

        async Task<HttpResponseMessage> SendAsync()
        {
            using HttpRequestMessage request = new(HttpMethod.Post, BranchSteps.At("branches"));
            request.Headers.Add("Idempotency-Key", key);
            request.Content = JsonContent.Create(
                new
                {
                    name = "Palermo",
                    type = "stand",
                    locality = BranchSteps.BuenosAires,
                }
            );
            return await client.SendAsync(request);
        }
    }

    [Test]
    [Arguments("PALERMO")]
    [Arguments(" palérmo ")]
    public async Task NameOfAnother_IsTaken_WhateverItsCaseAndAccents(string name)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        await client.NewAsync("Palermo");
        var other = await client.NewAsync("Belgrano");

        using var created = await client.CreateAsync(name);
        using var renamed = await client.EditAsync(other, new { name });

        foreach (var refused in new[] { created, renamed })
        {
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
            await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.name_taken");
        }
    }

    /// <summary>Some characters come apart when a name is folded to compare it.</summary>
    [Test]
    public async Task LongestName_IsKept_WhateverItIsWrittenWith()
    {
        using var client = app.Owner(await app.NewTenantAsync());

        using var created = await client.CreateAsync(string.Concat(Enumerable.Repeat("\U0001D160", 80)));

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task NameOfABranchOfAnotherBusiness_IsFree()
    {
        using var one = app.Owner(await app.NewTenantAsync());
        using var other = app.Owner(await app.NewTenantAsync());
        await one.NewAsync("Palermo");

        using var created = await other.CreateAsync("Palermo");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task ClosedForGood_FreesItsName_AndDoesNotCount()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var closed = await client.NewAsync("Palermo");
        await app.CloseForGoodAsync(closed.Id());

        using var created = await client.CreateAsync("Palermo");
        var current = await client.JsonAsync("branches");
        var gone = await client.JsonAsync("branches?closed=true");
        var read = await client.JsonAsync($"branches/{closed.Id()}");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(current.GetProperty("items").EnumerateArray().Single().Id())
            .IsEqualTo((await created.JsonAsync()).Id());
        await Assert.That(gone.GetProperty("items").EnumerateArray().Single().Id()).IsEqualTo(closed.Id());
        await Assert.That((read.Text("state"), read.Line("missing"))).IsEqualTo(("closedForGood", string.Empty));
    }

    /// <summary>Two people at the same time never pass the maximum: they take turns.</summary>
    [Test]
    public async Task ManyCreationsAtOnce_NeverPassTheMaximum()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync("First");
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.branches
                (id, tenant_id, name, folded_name, type, offers, country, locality_code, is_address_public, currency,
                 created_at, created_by, modified_at, modified_by, version)
            SELECT gen_random_uuid(), tenant_id, 'B' || number, 'b' || number, type, offers, country, locality_code,
                   is_address_public, currency, now(), 'test', now(), 'test', 1
            FROM branches.branches, generate_series(1, 46) AS number
            WHERE tenant_id = '{business.Value}';
            {BranchSteps.ProfilesOfTheRest}
            """
        );
        using Barrier start = new(12);

        // 47 are there, so three of the twelve find a place.
        var answers = await Task.WhenAll(
            Enumerable
                .Range(0, 12)
                .Select(number =>
                    Task.Run(async () =>
                    {
                        start.SignalAndWait();
                        using var answer = await client.CreateAsync($"At once {number}");
                        return (answer.StatusCode, Problem: await answer.ProblemAsync());
                    })
                )
        );

        await Assert.That(answers.Count(answer => answer.StatusCode is HttpStatusCode.Created)).IsEqualTo(3);
        await Assert
            .That(
                answers.Count(answer =>
                    answer.StatusCode is HttpStatusCode.UnprocessableEntity
                    && answer.Problem.Contains("branches.branch.limit_reached", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(9);
    }

    /// <summary>
    /// What a client sends back is the header of what it read, and not a field of it. It changes with whatever the
    /// answer says, and an edit is stale only when the branch itself changed.
    /// </summary>
    [Test]
    public async Task HeaderOfWhatWasRead_IsWhatAChangeSendsBack()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var created = await client.CreateAsync();
        var branch = await created.JsonAsync();
        BusinessSays(business, facts => facts with { Contact = new(null, null, null, null, null, null, null, null) });
        using var read = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));

        await Assert.That(created.Headers.ETag).IsNotNull();
        await Assert.That(read.Headers.ETag).IsNotNull();
        await Assert.That(read.Headers.ETag).IsNotEqualTo(created.Headers.ETag);

        using var edited = await SendAsync(created.Headers.ETag!.ToString());
        using var late = await SendAsync(read.Headers.ETag!.ToString());
        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);

        async Task<HttpResponseMessage> SendAsync(string seen)
        {
            using HttpRequestMessage request = new(HttpMethod.Patch, BranchSteps.At($"branches/{branch.Id()}"));
            request.Headers.TryAddWithoutValidation("If-Match", seen);
            request.Content = JsonContent.Create(new { name = "Belgrano" });
            return await client.SendAsync(request);
        }
    }

    [Test]
    public async Task Edit_ChangesWhatIsSent_AndNeedsTheVersionItSaw()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var edited = await client.EditAsync(
            branch,
            new
            {
                name = "Palermo Viejo",
                type = "takeaway",
                offers = DeliveryAndPickup,
            }
        );
        using var told = await client.EditProfileAsync(branch, new { language = "en", tags = WifiAndPets });
        using var late = await client.EditAsync(branch, new { name = "Otra" });
        using var lateToTell = await client.EditProfileAsync(branch, new { language = "es" });
        using HttpRequestMessage blind = new(HttpMethod.Patch, BranchSteps.At($"branches/{branch.Id()}"));
        blind.Content = JsonContent.Create(new { name = "Otra" });
        using var refused = await client.SendAsync(blind);
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(told.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(lateToTell.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That((int)refused.StatusCode).IsEqualTo(428);
        await Assert
            .That(
                (
                    read.Text("name"),
                    read.Text("type"),
                    read.GetProperty("profile").Text("language"),
                    read.Text("currency")
                )
            )
            .IsEqualTo(("Palermo Viejo", "takeaway", "en", "ARS"));
        await Assert
            .That((read.Line("offers"), read.GetProperty("profile").Line("tags")))
            .IsEqualTo(("pickup delivery", "wifi pets_allowed"));
    }

    [Test]
    public async Task Edit_WithWhatThereIsNot_TellsItAllAtOnce_AndChangesNothing()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await client.EditAsync(
            branch,
            new
            {
                name = "Otra",
                type = "castle",
                currency = "CHF",
            }
        );
        using var untold = await client.EditProfileAsync(branch, new { language = "xx", tags = WifiAndSauna });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await refused.ProblemAsync())
            .Contains("branches.type.unknown")
            .And.Contains("branches.currency.not_accepted");
        await Assert.That(untold.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await untold.ProblemAsync())
            .Contains("branches.branch.unknown_language")
            .And.Contains("tags[1]");
        await Assert.That((await client.JsonAsync($"branches/{branch.Id()}")).Text("name")).IsEqualTo("Palermo");
    }

    [Test]
    [Arguments("dining_room", "food_truck")]
    [Arguments("food_truck", "stand")]
    public async Task FoodTruck_IsNotMadeNorUnmadeByAnEdition(string from, string to)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync(type: from);

        using var refused = await client.EditAsync(branch, new { type = to });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.type.needs_conversion");
    }

    [Test]
    public async Task Deleted_IsGone_WithItsSchedule_AndItsNameIsFree()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var late = await client.ChangeAsync(HttpMethod.Delete, branch, version: 7);
        using var deleted = await client.ChangeAsync(HttpMethod.Delete, branch);
        using var read = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));
        using var again = await client.CreateAsync();

        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.day_rules WHERE schedule_id = '{branch.Id()}'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task BranchThatWorkedOnce_IsNotDeleted()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        await app.CloseForGoodAsync(branch.Id());

        using var refused = await client.ChangeAsync(HttpMethod.Delete, branch);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.was_in_service");
    }

    /// <summary>Whoever reads while others come and go sees each branch whole, or does not see it.</summary>
    [Test]
    public async Task ListWhileBranchesComeAndGo_NeverFails()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync("Always there");
        using CancellationTokenSource over = new(TimeSpan.FromSeconds(4));

        var changing = Enumerable
            .Range(0, 4)
            .Select(number =>
                Task.Run(async () =>
                {
                    while (!over.IsCancellationRequested)
                    {
                        var branch = await client.NewAsync($"Comes and goes {number}");
                        using var gone = await client.ChangeAsync(HttpMethod.Delete, branch);
                    }
                })
            );
        var reading = Enumerable
            .Range(0, 8)
            .Select(_ =>
                Task.Run(async () =>
                {
                    List<HttpStatusCode> answers = [];
                    while (!over.IsCancellationRequested)
                    {
                        using var answer = await client.GetAsync(BranchSteps.At("branches"));
                        answers.Add(answer.StatusCode);
                    }

                    return answers;
                })
            )
            .ToArray();
        await Task.WhenAll([.. changing, .. reading]);

        var failed = reading
            .SelectMany(task => task.GetAwaiter().GetResult())
            .Where(code => code is not HttpStatusCode.OK);
        await Assert.That(failed).IsEmpty();
    }

    [Test]
    public async Task BusinessThatDoesNotWork_IsSaid_AndItsBranchesAreOnlyLookedAt()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        BusinessSays(business, facts => facts with { IsActive = false });

        var read = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(read.GetProperty("isBusinessActive").GetBoolean()).IsFalse();
        await Assert.That(read.Text("state")).IsEqualTo("inPreparation");
        await Assert.That(read.Line("permissions")).IsEqualTo("branches.branch.view");
    }

    private void BusinessSays(
        Platform.Application.Abstractions.Tenancy.TenantId business,
        Func<Frappe.Businesses.Contracts.BusinessFacts, Frappe.Businesses.Contracts.BusinessFacts> change
    ) => app.Businesses.Say(business, change(app.Businesses.Of(business)));
}
