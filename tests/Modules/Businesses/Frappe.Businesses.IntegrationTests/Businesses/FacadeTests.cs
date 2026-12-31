using System.Text.Json;
using Frappe.Businesses.Contracts;

namespace Frappe.Businesses.IntegrationTests.Businesses;

/// <summary>
/// What another module is told of a business, asked the way it does: in the middle of the work of that business.
/// </summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class FacadeTests(BusinessesApp app)
{
    private static readonly string[] Others = ["bar"];

    [Test]
    public async Task Business_IsToldWhole()
    {
        var person = Guid.CreateVersion7();
        using var client = app.Person(person);
        using var created = await client.CreateAsync(
            new
            {
                name = "La Esquina",
                mainType = "restaurant",
                otherTypes = Others,
                language = "es-AR",
                description = "Cocina de barrio.",
                contact = new
                {
                    phone = "+54 9 11 5555-0000",
                    whatsapp = "+54 9 11 5555-0001",
                    email = "hola@laesquina.com",
                    website = "laesquina.com",
                    instagram = "@laesquina",
                    facebook = "laesquina.f",
                    tiktok = "laesquina.t",
                    x = "laesquina_x",
                },
            }
        );
        var business = (await created.JsonAsync()).GetProperty("id").GetGuid();

        var facts = (await app.AskAsync(business, (facade, token) => facade.GetAsync(token))).Value;

        // As JSON, because two lists with the same inside are not equal.
        BusinessContact contact = new(
            "+5491155550000",
            "+5491155550001",
            "hola@laesquina.com",
            "https://laesquina.com",
            "laesquina",
            "laesquina.f",
            "laesquina.t",
            "laesquina_x"
        );
        BusinessText description = new("Cocina de barrio.", "es-AR");
        BusinessFacts expected = new(true, "La Esquina", "es-AR", ["restaurant", "bar"], description, contact);
        await Assert.That(JsonSerializer.Serialize(facts)).IsEqualTo(JsonSerializer.Serialize(expected));
        await Assert.That(facts.ToString()).DoesNotContain("5555").And.DoesNotContain("@").And.DoesNotContain("Cocina");
    }

    [Test]
    public async Task WhatWasNotSaid_IsNothing()
    {
        var business = await app.NewBusinessAsync(Guid.CreateVersion7());

        var facts = (await app.AskAsync(business, (facade, token) => facade.GetAsync(token))).Value;
        var logo = await app.AskAsync(business, (facade, token) => facade.GetMailLogoAsync(token));

        await Assert.That(facts.Description).IsNull();
        await Assert.That(facts.Contact).IsEqualTo(new BusinessContact(null, null, null, null, null, null, null, null));
        await Assert.That(logo.IsSuccess).IsTrue();
        await Assert.That(logo.Value).IsNull();
    }

    [Test]
    [Arguments("closing")]
    [Arguments("suspended")]
    public async Task BusinessThatStopped_DoesNotWork_AndIsStillRead(string state)
    {
        var business = await app.NewBusinessAsync(Guid.CreateVersion7());
        await app.BringToAsync(business, state);

        var facts = await app.AskAsync(business, (facade, token) => facade.GetAsync(token));

        await Assert.That(facts.Value.IsActive).IsFalse();
        await Assert.That(facts.Value.Name).IsEqualTo("La Esquina");
    }

    [Test]
    [Arguments("archived")]
    [Arguments("erased")]
    public async Task BusinessNobodyEnters_IsNotFound(string state)
    {
        var business = await app.NewBusinessAsync(Guid.CreateVersion7());
        await app.BringToAsync(business, state);

        var facts = await app.AskAsync(business, (facade, token) => facade.GetAsync(token));

        await Assert.That(facts.Error.Code).IsEqualTo("businesses.business.not_found");
        // What happened before is still told to the owners, and what was erased has none.
        var owners = await app.AskAsync(business, (facade, token) => facade.ListOwnersAsync(token));
        await Assert.That(owners.Value).Count().IsEqualTo(state is "archived" ? 1 : 0);
    }

    [Test]
    public async Task Owners_AreToldByTheirIds_ThePrimaryOneFirst()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id);
        var martin = await app.JoinAsync(juana, business);
        var eva = await app.JoinAsync(juana, business, "Eva");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE businesses.businesses SET primary_owner_id = '{martin.Id}' WHERE id = '{business}'"
        );

        var owners = await app.AskAsync(business, (facade, token) => facade.ListOwnersAsync(token));

        await Assert.That(string.Join(' ', owners.Value)).IsEqualTo($"{martin.Id} {juana.Id} {eva.Id}");
    }

    [Test]
    public async Task Logo_IsTheOneItsMailsCarry()
    {
        var business = await app.NewBusinessAsync(Guid.CreateVersion7());
        await app.ExecuteAsOwnerAsync(
            $"INSERT INTO businesses.mail_logos (business_id, tenant_id, png) VALUES ('{business}', '{business}', '\\x89504e47')"
        );

        var logo = await app.AskAsync(business, (facade, token) => facade.GetMailLogoAsync(token));

        await Assert.That(Convert.ToHexString(logo.Value!.Value.Span)).IsEqualTo("89504E47");
    }
}
