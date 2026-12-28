using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Contracts;
using Frappe.Platform.Messaging;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>Work of no tenant tells each tenant to do its part, and nobody else names one.</summary>
public sealed class MessageToATenantTests
{
    private static readonly TenantId First = new(Guid.Parse("0193b3a0-0000-7000-8000-00000000000a"));

    private static readonly TenantId Second = new(Guid.Parse("0193b3a0-0000-7000-8000-00000000000b"));

    [Test]
    public async Task Message_BelongsToTheTenantItNames_InTheLanguageOfThatOne()
    {
        var entries = Compose(PrincipalKind.System, tenant: null, messages =>
        {
            messages.SendTo(First, new EndRideV1(Guid.CreateVersion7()));
            messages.SendTo(Second, new EndRideV1(Guid.CreateVersion7()));
        });

        await Assert
            .That(entries.Select(entry => entry.Envelope.TenantId))
            .IsEquivalentTo(new TenantId?[] { First, Second });
        await Assert.That(entries.All(entry => entry.Envelope.Locale is null)).IsTrue();
        await Assert
            .That(entries.Select(entry => entry.Envelope.Id).Distinct(StringComparer.Ordinal).Count())
            .IsEqualTo(2);
    }

    [Test]
    public async Task Message_SentWithNoName_StillNeedsTheTenantOfItsWork()
    {
        var failure = await Assert
            .That(() =>
                Compose(PrincipalKind.System, tenant: null, messages =>
                    messages.Send(new EndRideV1(Guid.CreateVersion7()))
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("has no tenant");
    }

    [Test]
    [Arguments(PrincipalKind.User, false)]
    [Arguments(PrincipalKind.Anonymous, false)]
    [Arguments(PrincipalKind.System, true)]
    public async Task Tenant_IsNamedOnlyByThePlatform_InWorkOfNone(PrincipalKind kind, bool isInTenant)
    {
        var failure = await Assert
            .That(() =>
                Compose(kind, isInTenant ? First : null, messages =>
                    messages.SendTo(First, new EndRideV1(Guid.CreateVersion7()))
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(EndRideV1)).And.Contains("by name");
    }

    /// <summary>The platform runs a message somebody's request sent, and that person may have chosen what is in it.</summary>
    [Test]
    public async Task Tenant_IsNeverNamed_InWorkAPersonStarted_HoweverManyMessagesAgo()
    {
        var failure = await Assert
            .That(() =>
                Compose(
                    PrincipalKind.System,
                    tenant: null,
                    messages => messages.SendTo(First, new EndRideV1(Guid.CreateVersion7())),
                    SpanishWork.Ana
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(EndRideV1)).And.Contains("a person started");
    }

    [Test]
    public async Task Tenant_WithNoId_IsRefused() =>
        await Assert
            .That(() =>
                Compose(PrincipalKind.System, tenant: null, messages =>
                    messages.SendTo(default, new EndRideV1(Guid.CreateVersion7()))
                )
            )
            .Throws<ArgumentException>();

    private static List<OutboxEntry> Compose(
        PrincipalKind kind,
        TenantId? tenant,
        Action<IMessageSender> send,
        ActorReference? initiator = null
    )
    {
        MessageCatalog catalog = new([new ModuleDescriptor("platform", [typeof(MessageToATenantTests).Assembly])]);
        PendingMessages messages = new(catalog);
        using var services = new ServiceCollection()
            .AddSingleton<ITriggerContext>(new SpanishWork { Initiator = initiator })
            .AddSingleton<ICurrentPrincipal>(new Caller(kind, tenant))
            .AddSingleton(messages)
            .BuildServiceProvider();
        send(messages);

        return new OutboxComposer(catalog, TimeProvider.System).Compose(services, [], [], tenant);
    }

    [Command("platform.ride.end")]
    internal sealed record EndRideV1(Guid RideId) : IIntegrationCommand;

    private sealed record Caller(PrincipalKind Kind, TenantId? TenantId) : ICurrentPrincipal
    {
        public Actor Actor => Actor.System;

        public string? SubjectId => null;

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;
    }
}
