using Frappe.Identity.Application.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.UnitTests.Codes;

public sealed class KeyedCodesTests
{
    private static readonly RegistrationId Request = new(Guid.Parse("0198c1d2-0000-7000-8000-000000000001"));

    [Test]
    public async Task SameRequestAndNumber_AlwaysGiveTheSameCode()
    {
        var one = With(1).Of(Request, 1);
        var again = With(1).Of(Request, 1);

        await Assert.That(one.Value).IsEqualTo(again.Value);
        await Assert.That(one.IsSameAs(again)).IsTrue();
    }

    [Test]
    public async Task AnotherKey_AnotherNumberOrAnotherRequest_GivesAnotherCode()
    {
        var code = With(1).Of(Request, 1);

        string[] others =
        [
            With(2).Of(Request, 1).Value,
            With(1).Of(Request, 2).Value,
            With(1).Of(new RegistrationId(Guid.Parse("0198c1d2-0000-7000-8000-000000000002")), 1).Value,
        ];

        await Assert.That(others).DoesNotContain(code.Value);
        await Assert.That(others.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(3);
    }

    [Test]
    public async Task SameId_HasAnotherCode_ForAnotherPurpose()
    {
        var registration = With(1).Of(Request, 1);
        var reset = With(1).Of(new PasswordResetId(Request.Value), 1);

        await Assert.That(reset.Value).IsNotEqualTo(registration.Value);
    }

    [Test]
    public async Task Codes_FillTheWholeRange_WithTheirZeros()
    {
        var codes = Enumerable.Range(1, 2000).Select(number => With(1).Of(Request, number));

        var values = codes.Select(code => code.Value).ToArray();

        await Assert.That(values.All(value => value.Length == 6)).IsTrue();
        await Assert.That(values.Select(value => value[0]).Distinct().Count()).IsEqualTo(10);
    }

    private static KeyedCodes With(byte seed) =>
        new(Options.Create(new IdentityOptions { CodeKey = Convert.ToBase64String([.. Enumerable.Repeat(seed, 32)]) }));
}
