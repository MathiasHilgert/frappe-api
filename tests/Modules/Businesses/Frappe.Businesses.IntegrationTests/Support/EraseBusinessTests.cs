using System.Net;
using Frappe.Identity.Contracts;

namespace Frappe.Businesses.IntegrationTests.Support;

/// <summary>Somebody asks for their business to be deleted.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class EraseBusinessTests(BusinessesApp app)
{
    [Test]
    public async Task ErasedBusiness_LeavesOnlyItsId_AndSupportSeesHowItGoes()
    {
        var (juana, martin, business) = await NewPairAsync();
        await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        using var primary = app.Proven(juana);
        await app.LogoAsync(primary, business);
        using var offered = await primary.OfferAsync(business, martin);
        offered.EnsureSuccessStatusCode();
        using var newPrimary = app.Proven(martin);
        using var accepted = await newPrimary.AnswerOfferAsync(business, "acceptance");
        accepted.EnsureSuccessStatusCode();

        var (open, _) = await app.RunAsync("erase-business", "--tenant", $"{business}");
        using var closed = await newPrimary.CloseAsync(business);
        closed.EnsureSuccessStatusCode();
        await app.SupportAsync(business, "erase-business");

        await Assert.That(open).IsEqualTo(1);
        using var looked = await primary.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        await Assert.That(looked.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var erasing = await app.ShowAsync(business);
        await Assert.That(erasing.GetProperty("state").GetString()).IsEqualTo("erased");
        await Assert.That(erasing.GetProperty("owners").GetArrayLength()).IsEqualTo(0);
        await Assert.That(erasing.TryGetProperty("name", out _)).IsFalse();
        await Assert.That(erasing.GetProperty("erasure").GetProperty("missing").GetRawText()).Contains("businesses");

        await app.EmptyAsync();

        var erased = await app.ShowAsync(business);
        await Assert
            .That(erased.GetProperty("erasure").GetProperty("missing").GetRawText())
            .DoesNotContain("businesses")
            .And.DoesNotContain("translations")
            .And.DoesNotContain("media")
            .And.DoesNotContain("platform");
        await Assert.That(await LeftOfAsync(business)).IsEqualTo("businesses.businesses");
        // How many businesses somebody may have is of their account, and not of this one.
        await Assert.That(await LeftOfAsync(juana.Id)).IsEqualTo("businesses.creation_limits");
        await Assert.That(await LeftOfAsync(martin.Id)).IsEmpty();
        var (again, _) = await app.RunAsync("erase-business", "--tenant", $"{business}");
        var (back, _) = await app.RunAsync("recover-business", "--tenant", $"{business}");
        await Assert.That((again, back)).IsEqualTo((1, 1));
    }

    /// <summary>
    /// The tables of the module that name somebody or a business, found in the database: a new one is looked at without anybody
    /// remembering to. Messages go by themselves in days.
    /// </summary>
    private async Task<string> LeftOfAsync(Guid id)
    {
        var columns = await app.ScalarAsOwnerAsync<string[]>(
            """
            SELECT array_agg(table_schema || '.' || table_name || ':' || column_name)
            FROM information_schema.columns
            WHERE table_schema IN ('businesses', 'media', 'translations') AND data_type IN ('uuid', 'text')
              AND table_name NOT IN ('outbox_messages', 'inbox_messages', 'inbox_watermarks', 'webhook_inbox')
            """
        );
        SortedSet<string> left = new(StringComparer.Ordinal);
        foreach (var column in columns!)
        {
            var (table, name) = (column.Split(':')[0], column.Split(':')[1]);
            if (await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM {table} WHERE {name} = '{id}'") > 0)
                left.Add(table);
        }

        return string.Join(',', left);
    }

    private async Task<(IdentityPerson Juana, IdentityPerson Martin, Guid Business)> NewPairAsync()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        return (juana, await app.JoinAsync(juana, business), business);
    }
}
