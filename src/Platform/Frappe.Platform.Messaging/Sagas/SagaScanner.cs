using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging.Sagas;

/// <summary>Reads a saga class into one subscriber per message and per timeout it handles.</summary>
internal static class SagaScanner
{
    public static bool IsSaga(Type type) => StateOf(type) is not null;

    public static IEnumerable<SubscriberDescriptor> Subscribers(
        string module,
        Type saga,
        Func<Type, MessageDescriptor> describe
    )
    {
        var state = StateOf(saga)!;
        var messages = Closed(saga, typeof(IHandles<>)).ToList();
        var timeouts = Closed(saga, typeof(IHandlesTimeout<>)).ToList();
        if (Closed(saga, typeof(IStartedBy<>)).Count() != 1)
            throw new InvalidOperationException($"{saga.FullName} must be started by exactly one message.");

        Validate(saga, state, messages);
        return messages
            .Select(message => Subscriber(module, saga, describe(message), typeof(SagaSubscriber<,,>), state))
            .Concat(
                timeouts.Select(timeout =>
                    Subscriber(module, saga, describe(timeout), typeof(SagaTimeoutSubscriber<,,>), state)
                )
            )
            .ToList();
    }

    private static SubscriberDescriptor Subscriber(
        string module,
        Type saga,
        MessageDescriptor message,
        Type subscriber,
        Type state
    )
    {
        var consumer = $"{module}-{saga.Name}-{message.ClrType.Name}";
        return new SubscriberDescriptor
        {
            Subscriber = subscriber.MakeGenericType(saga, state, message.ClrType),
            Message = message,
            Module = module,
            Consumer = consumer,
            Trigger = TriggerDescriptor.For(TriggerKind.Saga, $"{saga.Name}.{message.ClrType.Name}", saga, saga) with
            {
                Module = module,
                Consumer = consumer,
                Policy = new SystemAttribute(),
            },
            RetryCodes = new HashSet<string>(StringComparer.Ordinal),
            LatestStateOnly = false,
        };
    }

    /// <summary>Building the model fails here, at startup, for a message the saga handles and does not correlate.</summary>
    private static void Validate(Type saga, Type state, IReadOnlyList<Type> messages)
    {
        var build = typeof(SagaModel<>).MakeGenericType(state).GetMethod(nameof(SagaModel<>.Of))!;
        _ = build.Invoke(
            obj: null,
            System.Reflection.BindingFlags.DoNotWrapExceptions,
            binder: null,
            [saga, messages],
            culture: null
        );
    }

    private static IEnumerable<Type> Closed(Type type, Type contract) =>
        type.GetInterfaces()
            .Where(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == contract)
            .Select(candidate => candidate.GetGenericArguments()[0]);

    private static Type? StateOf(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Saga<>))
                return current.GetGenericArguments()[0];
        }

        return null;
    }
}
