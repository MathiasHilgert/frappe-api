using Frappe.Branches.Infrastructure.Persistence.Options;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Options;

/// <summary>What there is to choose from is read by anybody, in their language.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class BranchOptionsTests(BranchesApp app)
{
    private const string Route = "v1/branch-options";

    [Test]
    public async Task EveryList_ComesInOneCall_InTheOrderOfTheFile()
    {
        using var client = app.Http();

        var options = await client.JsonAsync(Route);

        await Assert.That(Codes("types")).IsEqualTo("dining_room takeaway stand food_truck delivery_kitchen other");
        await Assert
            .That(Codes("tags"))
            .IsEqualTo(
                "patio rooftop_terrace pavement_tables private_room parking play_area wifi air_conditioning sockets high_chairs changing_table step_free_entrance accessible_toilet live_music sport_on_screen pets_allowed"
            );
        await Assert.That(Codes("moments")).IsEqualTo("breakfast brunch lunch tea dinner happy_hour");
        await Assert
            .That(
                string.Join(
                    ' ',
                    options
                        .GetProperty("reasons")
                        .EnumerateArray()
                        .Where(reason => reason.GetProperty("isForGood").GetBoolean())
                        .Select(reason => reason.Text("code"))
                )
            )
            .IsEqualTo("did_not_pay sold end_of_lease moved_to_another_city another_reason");

        string Codes(string list) =>
            string.Join(
                ' ',
                options
                    .GetProperty(list)
                    .EnumerateArray()
                    .Where(one => !one.GetProperty("isRetired").GetBoolean())
                    .Select(one => one.Text("code"))
            );
    }

    [Test]
    [Arguments("es", "Mesas en la acera", "es")]
    [Arguments("es-AR", "Mesas en la vereda", "es-AR")]
    [Arguments("pt-BR", "Mesas na calçada", "pt-BR")]
    [Arguments("ja", "Pavement tables", "en")]
    public async Task Options_AreInTheLanguageOfWhoeverReads(string asked, string name, string said)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(asked);

        using var response = await client.GetAsync(BranchSteps.At(Route));
        var tags = (await response.JsonAsync()).GetProperty("tags").EnumerateArray();

        await Assert.That(tags.Single(tag => tag.Text("code") is "pavement_tables").Text("name")).IsEqualTo(name);
        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([said]);
    }

    /// <summary>A branch keeps what it chose, so whoever reads it still learns its name.</summary>
    [Test]
    public async Task RetiredOption_IsListed_AndSaysSo()
    {
        await app.ExecuteAsOwnerAsync(
            """
            INSERT INTO branches.tags (id, name, position, tag_group, is_retired)
            SELECT 'ashtrays', name, 999, tag_group, true FROM branches.tags WHERE id = 'patio'
            ON CONFLICT DO NOTHING
            """
        );
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de");

        var tags = (await client.JsonAsync(Route)).GetProperty("tags").EnumerateArray().ToList();

        await Assert
            .That(tags.Single(tag => tag.Text("code") is "ashtrays").GetProperty("isRetired").GetBoolean())
            .IsTrue();
        await Assert
            .That(tags.Single(tag => tag.Text("code") is "wifi").GetProperty("isRetired").GetBoolean())
            .IsFalse();
    }

    [Test]
    public async Task EveryOption_IsWritten_InTheLanguagesOfThePlatform()
    {
        string[] languages = ["de", "en", "es", "fr", "it", "pt"];
        var listed = await BranchOptionsReferenceData.ReadAsync(CancellationToken.None);
        var texts = listed
            .Types.SelectMany(type => new[] { (type.Code, Text: type.Name), (type.Code, Text: type.Description) })
            .Concat(listed.Tags.Select(tag => (tag.Code, Text: tag.Name)))
            .Concat(listed.TagGroups.Select(group => (group.Code, Text: group.Name)))
            .Concat(listed.Moments.Select(moment => (moment.Code, Text: moment.Name)))
            .Concat(listed.Reasons.Select(reason => (reason.Code, Text: reason.Name)));

        foreach (var (code, text) in texts)
            await Assert.That(languages.Except(text.Keys, StringComparer.Ordinal)).IsEmpty().Because(code);
    }

    /// <summary>One that left the file is still there, so its key would take a tag on offer that names it.</summary>
    [Test]
    public async Task EveryTagOfTheFile_IsOfAGroupOfTheFile()
    {
        var listed = await BranchOptionsReferenceData.ReadAsync(CancellationToken.None);

        var unknown = listed
            .Tags.Select(tag => tag.Group)
            .Except(listed.TagGroups.Select(group => group.Code), StringComparer.Ordinal);

        await Assert.That(unknown).IsEmpty();
    }

    /// <summary>A group that left the file is kept, and what was of it still says what it was about.</summary>
    [Test]
    [NotInParallel("the lists are loaded again")]
    public async Task GroupThatLeftTheFile_IsRetired_AndStillNamesItsTags()
    {
        await app.ExecuteAsOwnerAsync(
            """
            INSERT INTO branches.tag_groups (id, name, position, is_retired)
            VALUES ('smoking', '{"en": "Smoking", "es": "Para fumar"}', 99, false);
            INSERT INTO branches.tags (id, name, position, tag_group, is_retired)
            VALUES ('smoking_room', '{"en": "Smoking room"}', 998, 'smoking', false);
            """
        );

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-MX");
        var tag = (await client.JsonAsync(Route))
            .GetProperty("tags")
            .EnumerateArray()
            .Single(one => one.Text("code") is "smoking_room");
        await Assert.That((tag.Text("group"), tag.Text("groupName"))).IsEqualTo(("smoking", "Para fumar"));
        await Assert.That(tag.GetProperty("isRetired").GetBoolean()).IsTrue();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    "SELECT string_agg(id, ' ' ORDER BY position) FROM branches.tag_groups WHERE NOT is_retired"
                )
            )
            .IsEqualTo("space comforts accessibility mood");
    }

    [Test]
    public async Task Tag_IsAlwaysOfAGroupThereIs()
    {
        var act = () =>
            app.ExecuteAsOwnerAsync(
                "INSERT INTO branches.tags (id, name, position, tag_group, is_retired) VALUES ('lost', '{}', 997, 'nothing', true)"
            );

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.ConstraintName).IsEqualTo("fk_tags_tag_groups_tag_group");
    }

    [Test]
    public async Task Application_CannotChangeTheGroups()
    {
        var act = async () =>
            await app.ScalarAsRuntimeAsync<string>(tenant: null, "UPDATE branches.tag_groups SET position = 1");

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test, NotInParallel("the lists are loaded again")]
    public async Task Options_LoadedAgain_ChangeNothing()
    {
        const string State = """
            SELECT string_agg(row, ',' ORDER BY row) FROM (
              SELECT 'type ' || id || xmin::text AS row FROM branches.branch_types WHERE NOT is_retired
              UNION ALL SELECT 'tag ' || id || xmin::text FROM branches.tags WHERE NOT is_retired
              UNION ALL SELECT 'group ' || id || xmin::text FROM branches.tag_groups WHERE NOT is_retired
              UNION ALL SELECT 'moment ' || id || xmin::text FROM branches.day_moments WHERE NOT is_retired
              UNION ALL SELECT 'reason ' || id || xmin::text FROM branches.closing_reasons WHERE NOT is_retired
            ) AS rows
            """;
        var before = await app.ScalarAsOwnerAsync<string>(State);

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        await Assert.That(await app.ScalarAsOwnerAsync<string>(State)).IsEqualTo(before);
    }

    /// <summary>A code is no title for whoever chooses.</summary>
    [Test]
    [Arguments("es", "Espacio Comodidades Accesibilidad Ambiente")]
    [Arguments("fr", "Espace Confort Accessibilité Ambiance")]
    public async Task EachGroupOfTags_IsNamed_InTheLanguageOfWhoeverReads(string language, string names)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var tags = (await client.JsonAsync(Route))
            .GetProperty("tags")
            .EnumerateArray()
            .Where(tag => !tag.GetProperty("isRetired").GetBoolean());

        await Assert
            .That(string.Join(' ', tags.Select(tag => tag.Text("groupName")).Distinct(StringComparer.Ordinal)))
            .IsEqualTo(names);
    }
}
