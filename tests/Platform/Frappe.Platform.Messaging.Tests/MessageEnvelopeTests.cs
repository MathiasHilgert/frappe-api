using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Messaging.Tests;

public sealed class MessageEnvelopeTests
{
    private static readonly MessageEnvelope Full = new()
    {
        Id = "0193b3a0-0000-7000-8000-000000000001",
        Source = "frappe.gadgets",
        Type = "frappe.gadgets.gadget.built.v1",
        Time = new DateTimeOffset(2026, 3, 4, 5, 6, 7, 890, TimeSpan.Zero),
        TenantId = new TenantId(Guid.Parse("0193b3a0-0000-7000-8000-00000000000a")),
        CorrelationId = "correlation-1",
        CausationId = "0193b3a0-0000-7000-8000-000000000002",
        TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01",
        AggregateId = "0193b3a0-0000-7000-8000-000000000003",
        AggregateVersion = 7,
        ExpiresAt = new DateTimeOffset(2026, 3, 4, 5, 7, 0, TimeSpan.Zero),
        Locale = Locale.Create("es-AR").Value,
        Initiator = new ActorReference("person", "0193b3a0-0000-7000-8000-000000000004"),
    };

    [Test]
    public async Task Envelope_WrittenToHeaders_ReadsBackEqual()
    {
        var read = MessageEnvelope.TryRead(Full.ToHeaders(), isGlobal: false, out var envelope, out _);

        await Assert.That(read).IsTrue();
        await Assert.That(envelope).IsEqualTo(Full);
    }

    [Test]
    public async Task Headers_UseCloudEventsBinaryModeNames()
    {
        var headers = Full.ToHeaders();

        await Assert.That(headers["ce-specversion"]).IsEqualTo("1.0");
        await Assert.That(headers["ce-id"]).IsEqualTo(Full.Id);
        await Assert.That(headers["ce-type"]).IsEqualTo(Full.Type);
        await Assert.That(headers["ce-time"]).IsEqualTo("2026-03-04T05:06:07.8900000+00:00");
        await Assert.That(headers["ce-tenantid"]).IsEqualTo("0193b3a0-0000-7000-8000-00000000000a");
        await Assert.That(headers["ce-aggregateversion"]).IsEqualTo("7");
        await Assert.That(headers["ce-locale"]).IsEqualTo("es-AR");
        await Assert.That(headers["ce-initiatortype"]).IsEqualTo("person");
        await Assert.That(headers["ce-initiatorid"]).IsEqualTo("0193b3a0-0000-7000-8000-000000000004");
    }

    [Test]
    public async Task OptionalAttributesWithoutAValue_AreLeftOut()
    {
        var headers = (
            Full with
            {
                CausationId = null,
                TraceParent = null,
                AggregateId = null,
                AggregateVersion = null,
                ExpiresAt = null,
                Locale = null,
                Initiator = null,
            }
        ).ToHeaders();

        await Assert
            .That(headers.Keys.Order(StringComparer.Ordinal))
            .IsEquivalentTo(
                MessageHeaders
                    .Required.Append(MessageHeaders.SpecVersion)
                    .Append(MessageHeaders.TenantId)
                    .Order(StringComparer.Ordinal)
            );
    }

    [Test]
    [Arguments(MessageHeaders.Id)]
    [Arguments(MessageHeaders.Source)]
    [Arguments(MessageHeaders.Type)]
    [Arguments(MessageHeaders.Time)]
    [Arguments(MessageHeaders.TenantId)]
    [Arguments(MessageHeaders.CorrelationId)]
    public async Task MissingRequiredAttribute_IsNamed(string attribute)
    {
        Dictionary<string, string> headers = new(Full.ToHeaders(), StringComparer.Ordinal);
        headers.Remove(attribute);

        var read = MessageEnvelope.TryRead(headers, isGlobal: false, out _, out var missing);

        await Assert.That(read).IsFalse();
        await Assert.That(missing).IsEqualTo(attribute);
    }

    [Test]
    [Arguments(MessageHeaders.Time, "yesterday")]
    [Arguments(MessageHeaders.TenantId, "not-a-tenant")]
    public async Task MalformedRequiredAttribute_IsNamed(string attribute, string value)
    {
        Dictionary<string, string> headers = new(Full.ToHeaders(), StringComparer.Ordinal) { [attribute] = value };

        var read = MessageEnvelope.TryRead(headers, isGlobal: false, out _, out var missing);

        await Assert.That(read).IsFalse();
        await Assert.That(missing).IsEqualTo(attribute);
    }

    [Test]
    public async Task Initiator_WithNoId_IsStillSomebody_AndAnIdOfNoKindIsNobody()
    {
        var operated = Full with { Initiator = new ActorReference("operator", Id: null) };
        Dictionary<string, string> headers = new(Full.ToHeaders(), StringComparer.Ordinal);
        headers.Remove(MessageHeaders.InitiatorType);

        MessageEnvelope.TryRead(operated.ToHeaders(), isGlobal: false, out var read, out _);
        MessageEnvelope.TryRead(headers, isGlobal: false, out var unknown, out _);

        await Assert.That(read).IsEqualTo(operated);
        await Assert.That(unknown!.Initiator).IsNull();
    }

    [Test]
    public async Task GlobalEnvelope_CarriesNoTenant_AndReadsBackEqual()
    {
        var global = Full with { TenantId = null, Locale = null };

        var read = MessageEnvelope.TryRead(global.ToHeaders(), isGlobal: true, out var envelope, out _);

        await Assert.That(global.ToHeaders().ContainsKey(MessageHeaders.TenantId)).IsFalse();
        await Assert.That(read).IsTrue();
        await Assert.That(envelope).IsEqualTo(global);
    }

    [Test]
    public async Task GlobalMessage_ThatNamesALanguage_IsReadWithoutIt()
    {
        var spoken = Full with { TenantId = null };

        var read = MessageEnvelope.TryRead(spoken.ToHeaders(), isGlobal: true, out var envelope, out _);

        // The language is of the one who caused it, and a global message is nobody's: its subscriber speaks none.
        await Assert.That(spoken.ToHeaders().ContainsKey(MessageHeaders.Locale)).IsTrue();
        await Assert.That(read).IsTrue();
        await Assert.That(envelope!.Locale).IsNull();
    }

    [Test]
    [Arguments("0193b3a0-0000-7000-8000-00000000000a")]
    [Arguments("")]
    public async Task GlobalMessage_ThatNamesATenant_IsRefused(string tenant)
    {
        Dictionary<string, string> headers = new(Full.ToHeaders(), StringComparer.Ordinal)
        {
            [MessageHeaders.TenantId] = tenant,
        };

        var read = MessageEnvelope.TryRead(headers, isGlobal: true, out _, out var refused);

        await Assert.That(read).IsFalse();
        await Assert.That(refused).IsEqualTo(MessageHeaders.TenantId);
    }
}
