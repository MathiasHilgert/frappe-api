using System.Net;
using System.Text.Json;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>Whoever has a link that was sent to their address registers with it, and types no code.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class InvitedRegistrationTests(IdentityApp app)
{
    [Test]
    public async Task WhoeverHasTheLink_HasAnAccountWithItsAddress_AndIsSignedIn()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-AR");

        using var answer = await client.RegisterInvitedAsync(app.LinkTo(email.ToUpperInvariant()));

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Created);
        using var signedIn = app.With(await answer.TokenAsync());
        var me = await signedIn.GetFromJsonAsync<JsonElement>(RegistrationSteps.At("v1/me"));
        await Assert.That(me.GetProperty("email").GetString()).IsEqualTo(email);
        await Assert.That(me.GetProperty("givenName").GetString()).IsEqualTo("Martín");
        await Assert.That(me.GetProperty("locale").GetString()).IsEqualTo("es-AR");
        await Assert.That(me.GetProperty("pendingDocuments").GetArrayLength()).IsEqualTo(0);
        using var later = await client.SignInAsync(email, RegistrationSteps.Password);
        await Assert.That(later.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    /// <summary>Two units of work: one before what is slow, and one after it.</summary>
    [Test]
    public async Task Registering_AsksNoMoreThanItSays()
    {
        using var client = app.Http();
        using var before = await client.RegisterInvitedAsync(app.LinkTo(RegistrationSteps.NewAddress()));
        using StatementRecorder recorder = new();

        using var answer = await client.RegisterInvitedAsync(app.LinkTo(RegistrationSteps.NewAddress()));

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Created);
        // Whether the address or the link was used, the documents in force, whether this opened a session before, and the save.
        await Assert.That(recorder.Statements).Count().IsEqualTo(4);
        foreach (
            var statement in recorder.Statements.Where(one => one.Text.Contains("link_id =", StringComparison.Ordinal))
        )
        {
            var reads = await app.ReadsOfAsync(tenant: null, statement);
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
        }
    }

    [Test]
    public async Task LinkNobodySent_MakesNoAccount()
    {
        using var client = app.Http();

        using var answer = await client.RegisterInvitedAsync("not-a-token");

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await answer.CodeOfProblemAsync()).IsEqualTo("identity.registration.link_not_found");
    }

    /// <summary>Nobody gets into an account because its address was invited: whoever has it signs in.</summary>
    [Test]
    public async Task AddressWithAnAccount_GetsNoOther_AndNoSession()
    {
        var person = await app.SignedUpAsync();
        using var client = app.Http();

        using var answer = await client.RegisterInvitedAsync(app.LinkTo(person.Email), "otra frase cualquiera");
        using var theirs = await client.SignInAsync(person.Email, RegistrationSteps.Password);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await answer.CodeOfProblemAsync()).IsEqualTo("identity.registration.account_exists");
        await Assert.That(theirs.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task LinkUsedManyTimesAtOnce_MakesOneAccount()
    {
        var token = app.LinkTo(RegistrationSteps.NewAddress());
        using var client = app.Http();

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.RegisterInvitedAsync(token)));

        List<string?> told = [];
        foreach (var answer in answers)
        {
            told.Add(answer.IsSuccessStatusCode ? "registered" : await answer.CodeOfProblemAsync());
            answer.Dispose();
        }

        // Whoever comes second is never told which rule of the database stopped them.
        await Assert.That(told.Count(what => what is "registered")).IsEqualTo(1);
        await Assert.That(told.Count(what => what is "identity.registration.account_exists")).IsEqualTo(3);
    }

    /// <summary>
    /// The address is free again when its account moves, and the link is still in a mailbox. Whoever took an account would
    /// put another one in its place with it, and support would give that one back.
    /// </summary>
    [Test]
    public async Task LinkThatMadeAnAccount_MakesNoOther_WhenItsAddressIsFreeAgain()
    {
        var email = RegistrationSteps.NewAddress();
        var token = app.LinkTo(email);
        using var client = app.Http();
        using var first = await client.RegisterInvitedAsync(token);
        SessionSteps.Person taken = new(Guid.Empty, email, app.With(await first.TokenAsync()));
        await app.MovedAsync(taken, RegistrationSteps.NewAddress());

        using var again = await client.RegisterInvitedAsync(token);
        using var another = await client.RegisterInvitedAsync(app.LinkTo(email));

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await again.CodeOfProblemAsync()).IsEqualTo("identity.registration.link_not_found");
        await Assert.That(another.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    /// <summary>Codes tried by somebody who guesses keep nobody from the address they have just proven.</summary>
    [Test]
    public async Task WrongCodesOfBefore_AreForgotten()
    {
        var email = RegistrationSteps.NewAddress();
        await using var scope = app.Services.CreateAsyncScope();
        var failures = scope.ServiceProvider.GetRequiredService<ICodeFailures>();
        var address = Email.Create(email).Value;
        for (var wrong = 0; wrong < 20; wrong++)
            await failures.CountAsync(address, CancellationToken.None);

        var before = await failures.WaitAsync(address, CancellationToken.None);
        using var client = app.Http();

        using var answer = await client.RegisterInvitedAsync(app.LinkTo(email));

        await Assert.That(before).IsNotNull();
        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await failures.WaitAsync(address, CancellationToken.None)).IsNull();
    }

    /// <summary>A registration that was waiting for its code is of the same address, and gives no second account.</summary>
    [Test]
    public async Task CodeThatWasWaiting_IsGoodNoMore()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var waiting = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);
        using var invited = await client.RegisterInvitedAsync(app.LinkTo(email));

        using var late = await client.ConfirmAsync(waiting, code);

        await Assert.That(invited.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await late.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
    }

    [Test]
    public async Task OldTerms_AndLeakedPasswords_AreRefusedAsInAnyRegistration()
    {
        var token = app.LinkTo(RegistrationSteps.NewAddress());
        using var client = app.Http();

        using var old = await client.RegisterInvitedAsync(token, terms: "older");
        using var leaked = await client.RegisterInvitedAsync(token, LeaksServer.Leaked);
        using var right = await client.RegisterInvitedAsync(token);

        await Assert.That(await old.CodeOfProblemAsync()).IsEqualTo("identity.legal_document.outdated");
        await Assert.That(await leaked.CodeOfProblemAsync()).IsEqualTo("identity.password.leaked");
        await Assert.That(right.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    [Arguments(0)]
    [Arguments(513)]
    public async Task TokenThatCannotBeOne_IsAMistakeOfTheRequest(int length)
    {
        using var client = app.Http();

        using var answer = await client.RegisterInvitedAsync(new string('a', length));

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await answer.Content.ReadAsStringAsync()).Contains("identity.address_token.invalid");
    }
}
