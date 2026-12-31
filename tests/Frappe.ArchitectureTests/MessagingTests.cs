using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Contracts;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Triggers;

namespace Frappe.ArchitectureTests;

/// <summary>
/// Rules over the messages of every module. They need every module at once, which is why they are tests and not
/// analyzers: an analyzer sees one compilation.
/// </summary>
public sealed class MessagingTests
{
    /// <summary>What sagas handle: they live in Application, and the platform consumes for them.</summary>
    private static readonly IReadOnlyList<(Type Saga, Type Message)> Handled =
    [
        .. PlatformAssemblies
            .ModuleApplication.SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type =>
                Closed(type, typeof(IHandles<>))
                    .Concat(Closed(type, typeof(IHandlesTimeout<>)))
                    .Select(contract => (type, contract.GetGenericArguments()[0]))
            ),
    ];

    private static readonly IReadOnlyList<(Type Subscriber, Type Message)> Subscriptions =
    [
        .. PlatformAssemblies
            .ModulePresentation.SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type =>
                Closed(type, typeof(ISubscriber<>)).Select(contract => (type, contract.GetGenericArguments()[0]))
            ),
        .. Handled,
    ];

    private static readonly IReadOnlyList<(Type Publisher, Type Message)> Publications =
    [
        .. PlatformAssemblies
            .ModuleApplication.SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type =>
                Closed(type, typeof(IPublisher<,>)).Select(contract => (type, contract.GetGenericArguments()[1]))
            ),
    ];

    private static readonly IReadOnlyList<Type> Messages =
    [
        .. PlatformAssemblies
            .ModuleContracts.Concat(PlatformAssemblies.ModuleApplication)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type =>
                type is { IsClass: true, IsAbstract: false }
                && (
                    typeof(IIntegrationEvent).IsAssignableFrom(type)
                    || typeof(IIntegrationCommand).IsAssignableFrom(type)
                    || typeof(IInternalMessage).IsAssignableFrom(type)
                )
            ),
    ];

    [Test]
    public async Task ReferenceModule_DeclaresEveryKindOfMessage()
    {
        // Guards the rules below against passing because nothing was found.
        await Assert.That(Messages.Count(typeof(IIntegrationEvent).IsAssignableFrom)).IsGreaterThan(0);
        await Assert.That(Messages.Count(typeof(IIntegrationCommand).IsAssignableFrom)).IsGreaterThan(0);
        await Assert.That(Messages.Count(typeof(IInternalMessage).IsAssignableFrom)).IsGreaterThan(0);
        await Assert.That(Subscriptions.Count).IsGreaterThan(Handled.Count);
        await Assert.That(Handled.Count).IsGreaterThan(0);
        await Assert.That(Publications.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task EveryMessage_DeclaresAValidContract()
    {
        var subjects = Messages.Select(message => MessageDescriptor.Of(message).Subject).ToList();

        await Assert.That(subjects.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(subjects.Count);
    }

    [Test]
    public async Task EveryAsynchronousCommand_HasExactlyOneConsumer()
    {
        var wrong = Messages
            .Where(typeof(IIntegrationCommand).IsAssignableFrom)
            .Where(command => Subscriptions.Count(subscription => subscription.Message == command) != 1);

        await Assert.That(wrong.Select(command => command.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task EverySubscribedEvent_IsPublishedBySomeone()
    {
        var orphans = Subscriptions
            .Where(subscription => typeof(IIntegrationEvent).IsAssignableFrom(subscription.Message))
            .Where(subscription => Publications.All(publication => publication.Message != subscription.Message));

        await Assert.That(orphans.Select(subscription => subscription.Subscriber.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task Contracts_NeverDeclareAModulePrivateMessage()
    {
        var leaked = PlatformAssemblies
            .ModuleContracts.SelectMany(assembly => assembly.GetTypes())
            .Where(typeof(IInternalMessage).IsAssignableFrom);

        await Assert.That(leaked.Select(type => type.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task CommandsAndModulePrivateMessages_AreConsumedOnlyByTheirOwnModule()
    {
        var foreign = Subscriptions
            .Where(subscription => !typeof(IIntegrationEvent).IsAssignableFrom(subscription.Message))
            .Where(subscription =>
                !string.Equals(
                    MessageDescriptor.Of(subscription.Message).Module,
                    TriggerDescriptor.ModuleOf(subscription.Subscriber.Assembly),
                    StringComparison.Ordinal
                )
            );

        await Assert.That(foreign.Select(subscription => subscription.Subscriber.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task EventsAndModulePrivateMessages_ArePublishedOnlyByTheirOwnModule()
    {
        var foreign = Publications.Where(publication =>
            !string.Equals(
                MessageDescriptor.Of(publication.Message).Module,
                TriggerDescriptor.ModuleOf(publication.Publisher.Assembly),
                StringComparison.Ordinal
            )
        );

        await Assert.That(foreign.Select(publication => publication.Publisher.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task NoMessage_CarriesAPersonalValue()
    {
        // Messages carry ids only: personal data lives in one place, and erasure never has to reach the outbox.
        var personal = Messages.SelectMany(message =>
            message
                .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(property => IsPersonal(property.PropertyType))
                .Select(property => $"{message.FullName}.{property.Name}")
        );

        await Assert.That(personal.ToArray()).IsEmpty();
    }

    private static bool IsPersonal(Type type) =>
        type.IsDefined(typeof(PersonalAttribute), inherit: false)
        || type.IsDefined(typeof(PersonalDataAttribute), inherit: false)
        || (Nullable.GetUnderlyingType(type) is { } underlying && IsPersonal(underlying))
        || (type.IsGenericType && type.GetGenericArguments().Any(IsPersonal))
        || (type.IsArray && IsPersonal(type.GetElementType()!));

    private static IEnumerable<Type> Closed(Type type, Type definition) =>
        type is { IsClass: true, IsAbstract: false }
            ? type.GetInterfaces()
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == definition)
            : [];
}
