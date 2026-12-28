using System.Net;

namespace Frappe.Businesses.IntegrationTests.Owners;

/// <summary>Who stops being an owner, by whom, and how everybody hears of it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class OwnersTests(BusinessesApp app)
{
    [Test]
    public async Task RemovedOwner_IsOutAtOnce_AndIsTold()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id);
        var martin = await app.JoinAsync(juana, business);
        using var client = app.Proven(juana);

        using var removed = await client.DeleteAsync(At(business, martin.Id));

        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        using var gone = app.Person(martin);
        using var shut = await gone.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        await Assert.That(shut.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(1);
        var told = await app.MailAsync(martin.Email, "Ya no formas parte de La Esquina");
        await Assert.That(told.Text).Contains("Juana Pérez te quitó de los dueños.");
        await Assert.That(told.Text).DoesNotContain("https://");
    }

    [Test]
    [Arguments("open")]
    [Arguments("closing")]
    [Arguments("suspended")]
    public async Task Owner_LeavesOnTheirOwn_WhateverStateItIsIn(string state)
    {
        var juana = app.People.Register("Juana");
        var business = await app.NewBusinessAsync(juana.Id);
        var martin = await app.JoinAsync(juana, business);
        if (state is not "open")
            await app.BringToAsync(business, state);

        using var client = app.Person(martin);
        using var left = await client.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/me"));

        await Assert.That(left.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(1);
        await app.MailAsync(juana.Email, "Martín Gómez dejó La Esquina");
    }

    [Test]
    public async Task PrimaryOwner_NeitherLeavesNorIsRemoved()
    {
        var juana = app.People.Register("Juana");
        var business = await app.NewBusinessAsync(juana.Id);
        using var client = app.Proven(juana);

        using var left = await client.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/me"));
        using var removed = await client.DeleteAsync(At(business, juana.Id));

        await Assert.That(left.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await left.ProblemAsync()).Contains("businesses.owner.is_primary");
        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task OnlyThePrimaryOwner_RemovesOthers_WithTheirPassword()
    {
        var juana = app.People.Register("Juana");
        var business = await app.NewBusinessAsync(juana.Id);
        var martin = await app.JoinAsync(juana, business);
        var ana = await app.JoinAsync(juana, business, "Ana");
        using var other = app.Proven(martin);
        using var unproven = app.Person(juana);
        using var proven = app.Proven(juana);

        using var byAnother = await other.DeleteAsync(At(business, ana.Id));
        using var withoutPassword = await unproven.DeleteAsync(At(business, ana.Id));
        using var stranger = await proven.DeleteAsync(At(business, Guid.CreateVersion7()));

        await Assert.That(await byAnother.ProblemAsync()).Contains("businesses.owner.not_primary");
        await Assert.That(withoutPassword.IsSuccessStatusCode).IsFalse();
        await Assert.That(stranger.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(3);
    }

    [Test]
    public async Task OwnerWhoCannotBeRead_IsStillShown()
    {
        var juana = app.People.Register("Juana");
        var business = await app.NewBusinessAsync(juana.Id);
        var martin = await app.JoinAsync(juana, business);

        app.People.Forget(martin);

        var shown = (await app.OwnersAsync(juana, business)).Single(owner =>
            owner.GetProperty("personId").GetGuid() == martin.Id
        );
        await Assert.That(shown.GetProperty("role").GetString()).IsEqualTo("owner");
        await Assert.That(shown.TryGetProperty("email", out var email) && email.GetString() is not null).IsFalse();
    }

    private static Uri At(Guid business, Guid person) => BusinessSteps.At($"v1/businesses/{business}/owners/{person}");
}
