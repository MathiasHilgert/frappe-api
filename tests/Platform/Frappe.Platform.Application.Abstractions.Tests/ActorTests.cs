using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Application.Abstractions.Tests;

/// <summary>Who acts is a kind, an id and a name. The name stays where the work runs.</summary>
public sealed class ActorTests
{
    [Test]
    public async Task Actor_NeverShowsItsName_AloneNorInsideARecord()
    {
        var actor = Actor.Person("7f3a", "Ana Prueba");

        await Assert.That(actor.ToString()).DoesNotContain("Ana");
        await Assert.That(new Holder(actor).ToString()).DoesNotContain("Ana");
        await Assert.That(actor.ToString()).Contains("7f3a");
    }

    [Test]
    [Arguments(Actor.PersonType, true)]
    [Arguments(Actor.OperatorType, true)]
    [Arguments("integration", true)]
    [Arguments(Actor.SystemType, false)]
    [Arguments(Actor.AnonymousType, false)]
    public async Task OnlySomebody_StartsWork(string type, bool starts)
    {
        var reference = new Actor(type, "7f3a", "Ana Prueba").AsInitiator();

        await Assert.That(reference).IsEqualTo(starts ? new ActorReference(type, "7f3a") : null);
    }

    [Test]
    [Arguments(PrincipalKind.User, Actor.PersonType, "7f3a")]
    [Arguments(PrincipalKind.System, Actor.SystemType, null)]
    [Arguments(PrincipalKind.Anonymous, Actor.AnonymousType, null)]
    public async Task ActorOfAPrincipal_IsOfItsKind(PrincipalKind kind, string type, string? id)
    {
        await Assert.That(Actor.Of(kind, "7f3a")).IsEqualTo(new Actor(type, id, Name: null));
    }

    private sealed record Holder(Actor Actor);
}
