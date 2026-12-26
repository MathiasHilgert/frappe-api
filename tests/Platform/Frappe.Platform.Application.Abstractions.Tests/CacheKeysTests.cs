using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class CacheKeysTests
{
    private static readonly TenantId Tenant = new(Guid.Parse("0193b3a0-0000-7000-8000-00000000000a"));

    [Test]
    public async Task Key_CarriesTheTenantTheNameAndEveryPart()
    {
        var key = In(Tenant).For("widgets.label", "7", "page 2");

        await Assert.That(key.Value).IsEqualTo($"{Tenant}:widgets.label:7:page%202");
        await Assert.That(key.Family).IsNull();
    }

    [Test]
    public async Task LocalizedKey_AddsTheLanguage_AndSharesItsFamilyWithTheOthers()
    {
        var english = In(Tenant).Localized("widgets.label", "7");
        var spanish = In(Tenant, "es-AR").Localized("widgets.label", "7");

        await Assert.That(spanish.Value).IsEqualTo($"{Tenant}:widgets.label:7@es-AR");
        await Assert.That(english.Value).IsNotEqualTo(spanish.Value);
        await Assert.That(english.Family).IsEqualTo(spanish.Family);
    }

    [Test]
    public async Task KeyForAReader_AddsTheLanguageTheyReadIn_AndSharesItsFamilyWithTheOthers()
    {
        var portuguese = In(Tenant, reader: "pt-BR").ForReader("widgets.label", "7");
        var english = In(Tenant).ForReader("widgets.label", "7");

        await Assert.That(portuguese.Value).IsEqualTo($"{Tenant}:widgets.label:7@pt-BR");
        await Assert.That(english.Value).IsEqualTo($"{Tenant}:widgets.label:7@en");
        await Assert.That(portuguese.Family).IsEqualTo(english.Family);
        await Assert.That(portuguese.IsGlobal).IsFalse();
    }

    [Test]
    public async Task Part_CannotPassForAnotherKey()
    {
        var keys = In(Tenant);

        await Assert.That(keys.For("widgets.label", "a:b")).IsNotEqualTo(keys.For("widgets.label", "a", "b"));
        await Assert.That(keys.For("widgets.label", "7@es").Value).IsNotEqualTo($"{Tenant}:widgets.label:7@es");
    }

    [Test]
    public async Task WorkWithNoTenant_HasNoKeys()
    {
        var build = () => In(tenant: null).For("widgets.label", "7");

        await Assert.That(build).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task GlobalKey_IsTheSame_InEveryTenantAndInNone()
    {
        var key = In(tenant: null).Global("widgets.materials", "steel");

        await Assert.That(key.Value).IsEqualTo("global:widgets.materials:steel");
        await Assert.That(In(Tenant).Global("widgets.materials", "steel")).IsEqualTo(key);
        await Assert.That(In(Tenant).For("widgets.materials", "steel")).IsNotEqualTo(key);
        await Assert.That(key.IsGlobal).IsTrue();
        await Assert.That(In(Tenant).GlobalLocalized("widgets.materials").IsGlobal).IsTrue();
        await Assert.That(In(Tenant).For("widgets.materials", "steel").IsGlobal).IsFalse();
        await Assert.That(In(Tenant).Localized("widgets.materials").IsGlobal).IsFalse();
    }

    [Test]
    public async Task GlobalLocalizedKey_AddsTheLanguage_AndSharesItsFamilyWithTheOthers()
    {
        var english = In(tenant: null).GlobalLocalized("widgets.materials");
        var spanish = In(Tenant, "es-AR").GlobalLocalized("widgets.materials");

        await Assert.That(spanish.Value).IsEqualTo("global:widgets.materials@es-AR");
        await Assert.That(spanish.Family).IsEqualTo("global:widgets.materials");
        await Assert.That(english.Value).IsNotEqualTo(spanish.Value);
        await Assert.That(english.Family).IsEqualTo(spanish.Family);
    }

    [Test]
    [Arguments("label")]
    [Arguments("Widgets.Label")]
    [Arguments("widgets:label")]
    [Arguments("widgets.")]
    [Arguments("widgets.label\n")]
    public async Task NameWithoutItsModule_IsRefused(string name)
    {
        var build = () => In(Tenant).For(name);

        await Assert.That(build).Throws<ArgumentException>();
    }

    private static CacheKeys In(TenantId? tenant, string locale = "en", string? reader = null) =>
        new(new Someone(tenant), new Speaks(Locale.Create(locale).Value, Locale.Create(reader ?? locale).Value));

    private sealed record Someone(TenantId? TenantId) : ICurrentPrincipal
    {
        public PrincipalKind Kind => PrincipalKind.User;

        public Actor Actor => Actor.Of(Kind, SubjectId);

        public string? SubjectId => "user-1";

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;
    }

    private sealed record Speaks(Locale Locale, Locale Reader) : ICurrentLocale;
}
