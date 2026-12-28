using System.Net;

namespace Frappe.Widgets.IntegrationTests.Members;

/// <summary>Who belongs to a business is read once for each request, and each time: nobody keeps an access that ended.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class MembershipTests(WidgetsApp app)
{
    private static readonly object Sprocket = new
    {
        name = "Sprocket",
        parts = new[] { new { name = "Bolt", quantity = 4 } },
    };

    [Test]
    public async Task Request_IsDecidedWithTheMembershipItReadOnce()
    {
        var (person, tenant) = (Person(), await app.NewTenantAsync());
        using var client = app.Http(person with { Memberships = [tenant] }, tenant);

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(app.Members.TimesAsked(person.Subject)).IsEqualTo(1);
        var decided = app.Members.DecidedWith(person.Subject);
        await Assert.That(decided.Count).IsGreaterThan(0);
        await Assert
            .That(decided.All(one => one is not null && ReferenceEquals(one, app.Members.FoundOf(person.Subject))))
            .IsTrue();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AccessThatEnds_EndsWithTheNextRequest_AlsoForASessionPinnedToTheBusiness(bool isPinned)
    {
        var (person, tenant) = (Person(), await app.NewTenantAsync());
        using var client = app.Http(
            isPinned ? person with { Pinned = tenant } : person with { Memberships = [tenant] },
            tenant
        );
        using var before = await client.PostOnceAsync("widgets", Sprocket);

        app.Members.Expel(person.Subject);
        using var after = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(before.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ConnectionLostWhileItIsRead_IsTriedAgain()
    {
        var (person, tenant) = (Person(), await app.NewTenantAsync());
        app.Members.FailNext(person.Subject, new TimeoutException("The connection was lost."));
        using var client = app.Http(person with { Memberships = [tenant] }, tenant);

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(app.Members.TimesAsked(person.Subject)).IsEqualTo(2);
    }

    /// <summary>An outage of ours, so nobody is written down as a stranger.</summary>
    [Test]
    public async Task WhenNobodyCanSay_TheyAreAnsweredAsAStranger_AndNotRecordedAsOne()
    {
        var (person, tenant) = (Person(), await app.NewTenantAsync());
        app.Members.FailNext(person.Subject, new InvalidOperationException("It broke."));
        using var client = app.Http(person with { Memberships = [tenant] }, tenant);

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_entries WHERE actor_id = '{person.Subject}'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task SessionPinnedToAnotherBusiness_IsNotEvenAskedAbout()
    {
        var person = Person();
        var (pinned, named) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        using var client = app.Http(person with { Pinned = pinned, Memberships = [named] }, named);

        using var response = await client.PostOnceAsync("widgets", Sprocket);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(app.Members.TimesAsked(person.Subject)).IsEqualTo(0);
    }

    private static TestSession Person() =>
        new() { Subject = Guid.CreateVersion7().ToString("D"), Permissions = WidgetsClient.Permissions };
}
