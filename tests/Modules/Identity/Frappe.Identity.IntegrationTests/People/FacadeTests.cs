using Frappe.Identity.Application.Legal.GetLegalDocument;
using Frappe.Identity.Contracts;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Recoveries;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.People;

/// <summary>What another module is told of people, asked the way it does: in the middle of the work of a business.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class FacadeTests(IdentityApp app)
{
    [Test]
    public async Task PeopleSomebodyKnows_AreNamed_AndWhoeverHasNoAccountIsLeftOut()
    {
        var ana = await app.SignedUpAsync(language: "es-AR");
        var eva = await app.SignedUpAsync();

        var people = await AskAsync(
            (identity, token) => identity.ListPeopleAsync([ana.Id, Guid.NewGuid(), eva.Id, ana.Id], token)
        );

        await Assert
            .That(people.Value)
            .IsEquivalentTo([
                new IdentityPerson(ana.Id, "Martina", "Gómez", ana.Email, "es-AR"),
                new IdentityPerson(eva.Id, "Martina", "Gómez", eva.Email, "en"),
            ]);
        await Assert.That(people.Value[0].ToString()).DoesNotContain("Martina").And.DoesNotContain("@");
    }

    [Test]
    public async Task MoreThanTen_AreRefused_AndNobodyIsNothingToAsk()
    {
        var many = await AskAsync(
            (identity, token) =>
                identity.ListPeopleAsync([.. Enumerable.Range(0, 11).Select(_ => Guid.NewGuid())], token)
        );
        var none = await AskAsync((identity, token) => identity.ListPeopleAsync([], token));

        await Assert.That(many.Error.Code).IsEqualTo("identity.people.too_many");
        await Assert.That(none.Value).IsEmpty();
    }

    /// <summary>Such as one written with a key this replica does not have yet.</summary>
    [Test]
    public async Task SomebodyWhoCannotBeRead_IsLeftOut_AndTheRestAreNamed()
    {
        var (ana, eva) = (await app.SignedUpAsync(), await app.SignedUpAsync());
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.accounts SET given_name = (SELECT given_name FROM identity.accounts WHERE id = '{eva.Id}') WHERE id = '{ana.Id}'"
        );

        var people = await AskAsync((identity, token) => identity.ListPeopleAsync([ana.Id, eva.Id], token));

        await Assert.That(people.Value.Select(person => person.Id)).IsEquivalentTo([eva.Id]);
    }

    [Test]
    public async Task Address_IsWrittenToInTheLanguageOfItsAccount()
    {
        var ana = await app.SignedUpAsync(language: "es-AR");

        var hers = await AskAsync((identity, token) => identity.FindLanguageAsync(ana.Email, token));
        var nobodys = await AskAsync(
            (identity, token) => identity.FindLanguageAsync(RegistrationSteps.NewAddress(), token)
        );

        await Assert.That(hers.Value).IsEqualTo("es-AR");
        await Assert.That(nobodys.IsSuccess).IsTrue();
        await Assert.That(nobodys.Value).IsNull();
    }

    [Test]
    public async Task Address_HasAnAccountOrNot_HoweverItIsWritten()
    {
        var ana = await app.SignedUpAsync();

        var hers = await AskAsync(
            (identity, token) => identity.HasAccountAsync($" {ana.Email.ToUpperInvariant()} ", token)
        );
        var nobodys = await AskAsync(
            (identity, token) => identity.HasAccountAsync(RegistrationSteps.NewAddress(), token)
        );
        var wrong = await AskAsync((identity, token) => identity.HasAccountAsync("ana", token));

        await Assert.That(hers.Value).IsTrue();
        await Assert.That(nobodys.Value).IsFalse();
        await Assert.That(wrong.Error.Code).IsEqualTo("identity.email.invalid");
    }

    /// <summary>It outlives the change of address that says it, which is forgotten after a month.</summary>
    [Test]
    public async Task AccountThatSomebodyTook_IsToldWithWhenItWasTheirs()
    {
        var ana = await app.SignedUpAsync();
        var before = await AskAsync((identity, token) => identity.ListTakeoversAsync(ana.Id, token));
        await app.MovedAsync(ana, RegistrationSteps.NewAddress());
        var taken = await app.ScalarAsOwnerAsync<DateTime>(
            $"SELECT confirmed_at FROM identity.email_changes WHERE subject_id = '{ana.Id}'"
        );
        await app.GiveBackAsync(ana.Email);
        await app.ExecuteAsOwnerAsync($"DELETE FROM identity.email_changes WHERE subject_id = '{ana.Id}'");

        var after = await AskAsync((identity, token) => identity.ListTakeoversAsync(ana.Id, token));

        await Assert.That(before.Value).IsEmpty();
        var only = after.Value.Single();
        await Assert.That(only.TakenAt.UtcDateTime).IsEqualTo(taken);
        await Assert.That(only.GivenBackAt).IsGreaterThan(only.TakenAt);
    }

    /// <summary>Whoever shows the owners of a business asks it each time.</summary>
    [Test]
    public async Task EachQuestion_ReadsOnce_HoweverManyPeopleItIsAbout()
    {
        Guid[] people = [(await app.SignedUpAsync()).Id, (await app.SignedUpAsync()).Id, Guid.NewGuid()];
        using StatementRecorder recorder = new();

        var named = await AskAsync((identity, token) => identity.ListPeopleAsync(people, token));
        var nobodys = await AskAsync(
            (identity, token) => identity.HasAccountAsync(RegistrationSteps.NewAddress(), token)
        );
        Statement[] ofAccounts = [.. recorder.Statements];
        var none = await AskAsync((identity, token) => identity.ListTakeoversAsync(people[0], token));

        await Assert.That(named.Value).Count().IsEqualTo(2);
        await Assert.That(nobodys.Value).IsFalse();
        await Assert.That(none.Value).IsEmpty();
        await Assert.That(ofAccounts).Count().IsEqualTo(2);
        await Assert.That(recorder.Statements).Count().IsEqualTo(3);
        foreach (var statement in ofAccounts)
        {
            var reads = await app.ReadsOfAsync(tenant: null, statement);
            await Assert.That(reads).IsNotEmpty();
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
        }
    }

    private async Task<T> AskAsync<T>(Func<IIdentityFacade, CancellationToken, ValueTask<T>> ask)
    {
        var client = app.ClientFor(await app.NewTenantAsync());
        T? answer = default;
        await client.RunAsync<GetLegalDocument, IQueryHandler<GetLegalDocument, Result<LegalDocumentResponse>>, Result>(
            async (services, token) =>
            {
                answer = await ask(services.GetRequiredService<IIdentityFacade>(), token);
                return Result.Success;
            }
        );
        return answer!;
    }
}
