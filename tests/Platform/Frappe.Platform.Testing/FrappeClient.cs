using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Testing;

/// <summary>Runs work as one principal through the real trigger pipeline, the way a trigger would.</summary>
public sealed class FrappeClient
{
    private readonly FrappeApp _app;

    private readonly TriggerKind _kind;

    internal FrappeClient(FrappeApp app, TestPrincipal principal, TriggerKind kind)
    {
        _app = app;
        _kind = kind;
        Principal = principal;
    }

    public TestPrincipal Principal { get; }

    /// <summary>Dispatches a command to its handler inside one unit of work.</summary>
    public ValueTask<TriggerOutcome<T>> SendAsync<TCommand, T>(TCommand command)
        where TCommand : ICommand<T>
        where T : IOutcome =>
        RunAsync<TCommand, ICommandHandler<TCommand, T>, T>(
            (services, token) => services.GetRequiredService<ICommandHandler<TCommand, T>>().Handle(command, token)
        );

    /// <summary>Dispatches a query to its handler inside one read-only unit of work.</summary>
    public ValueTask<TriggerOutcome<T>> AskAsync<TQuery, T>(TQuery query)
        where TQuery : IQuery<T>
        where T : IOutcome =>
        RunAsync<TQuery, IQueryHandler<TQuery, T>, T>(
            (services, token) => services.GetRequiredService<IQueryHandler<TQuery, T>>().Handle(query, token)
        );

    /// <summary>
    /// Runs a body in place of the handler of <typeparamref name="TMessage"/>, under that message's policy.
    /// For tests that need to reach below a handler, for example to a repository or the DbContext.
    /// </summary>
    public ValueTask<TriggerOutcome<T>> RunAsync<TMessage, THandler, T>(
        Func<IServiceProvider, CancellationToken, ValueTask<T>> body
    )
        where T : IOutcome
    {
        var handler = _app.ImplementationOf(typeof(THandler));
        var invocation = new TriggerInvocation
        {
            Descriptor = TriggerDescriptor.For(_kind, handler.Name, typeof(TMessage), handler),
            Principal = Principal,
        };
        return _app.Pipeline.RunAsync(
            invocation,
            (scope, token) => body(scope.Services, token),
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );
    }
}
