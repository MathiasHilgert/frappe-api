using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Conventions;

namespace Frappe.Platform.Persistence.Tests;

public sealed class NamingTests
{
    public enum SampleState
    {
        Open = 0,
        PartiallyPaid = 1,
    }

    [Test]
    [Arguments("Open", "open")]
    [Arguments("PartiallyPaid", "partially_paid")]
    [Arguments("TenantId", "tenant_id")]
    [Arguments("HTTPStatus", "http_status")]
    public async Task SnakeCase_OfAPascalCaseName_SeparatesItsWords(string name, string expected)
    {
        await Assert.That(Naming.SnakeCase(name)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(SampleState.Open, "open")]
    [Arguments(SampleState.PartiallyPaid, "partially_paid")]
    public async Task EnumConverter_StoresTheSnakeCaseNameAndReadsItBack(SampleState state, string stored)
    {
        var converter = new SnakeCaseEnumConverter<SampleState>();

        await Assert.That(converter.ConvertToProvider(state)).IsEqualTo(stored);
        await Assert.That(converter.ConvertFromProvider(stored)).IsEqualTo(state);
    }
}
