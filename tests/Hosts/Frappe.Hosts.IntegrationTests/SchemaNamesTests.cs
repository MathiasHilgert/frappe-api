using System.Text.Json;
using Frappe.Hosting.Defaults.Internal.Http.OpenApi;
using Frappe.Platform.Domain;

namespace Frappe.Hosts.IntegrationTests;

public sealed class SchemaNamesTests
{
    private readonly SchemaNames _names = new();

    /// <summary>One of the two would be described as the other, and a client would be written against it.</summary>
    [Test]
    public async Task TwoTypesOfOneName_AreNotDescribed()
    {
        await Assert.That(NameOf(typeof(First.Line))).IsEqualTo("Line");
        await Assert.That(NameOf(typeof(First.Line))).IsEqualTo("Line");

        var failure = await Assert.That(() => NameOf(typeof(Second.Line))).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("First").And.Contains("Second");
    }

    /// <summary>The ids of two modules are the same text to whoever reads them.</summary>
    [Test]
    public async Task TwoIdsOfOneName_AreDescribedOnce()
    {
        await Assert.That(NameOf(typeof(First.OrderId))).IsEqualTo("OrderId");
        await Assert.That(NameOf(typeof(Second.OrderId))).IsEqualTo("OrderId");
    }

    private string? NameOf(Type type) => _names.Of(JsonSerializerOptions.Web.GetTypeInfo(type));

    private static class First
    {
        public readonly record struct OrderId(Guid Value) : IValueObject<Guid>;

        public sealed record Line(int Quantity);
    }

    private static class Second
    {
        public readonly record struct OrderId(Guid Value) : IValueObject<Guid>;

        public sealed record Line(string Name);
    }
}
