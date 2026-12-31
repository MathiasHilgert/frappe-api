using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>A database of its own: its connections are cut on purpose.</summary>
public sealed class LostConnectionApp : IdentityApp
{
    private int _commitsLeft;

    /// <summary>Whether an answer was to be lost, and the commit it is of never came.</summary>
    public bool IsStillToLose => Volatile.Read(ref _commitsLeft) > 0;

    /// <summary>
    /// A commit that writes lands, and whoever asked for it never hears of it. Only what a test asks for is counted: a
    /// message that is handled in the background commits too, and would take the place of the one a test means.
    /// </summary>
    /// <param name="commit">Which one, counting from now.</param>
    public void LoseTheAnswerOf(int commit)
    {
        if (IsStillToLose)
            throw new InvalidOperationException("The answer asked for before was never lost.");

        Volatile.Write(ref _commitsLeft, commit);
    }

    protected override void Configure(IServiceCollection services)
    {
        base.Configure(services);
        var real = services.Last(service => service.ServiceType == typeof(IUnitOfWorkFactory));
        services.Replace(
            ServiceDescriptor.Describe(
                typeof(IUnitOfWorkFactory),
                provider => new Factory(this, Real(provider, real)),
                real.Lifetime
            )
        );
    }

    private static IUnitOfWorkFactory Real(IServiceProvider provider, ServiceDescriptor real) =>
        (IUnitOfWorkFactory)(
            real.ImplementationFactory?.Invoke(provider)
            ?? ActivatorUtilities.CreateInstance(provider, real.ImplementationType!)
        );

    private sealed class Factory(LostConnectionApp app, IUnitOfWorkFactory real) : IUnitOfWorkFactory
    {
        [SuppressMessage(
            "Reliability",
            "CA2000:Dispose objects before losing scope",
            Justification = "Whoever opens the unit of work disposes it."
        )]
        public async ValueTask<IUnitOfWorkSession> BeginAsync(
            IServiceProvider scope,
            UnitOfWorkOptions options,
            CancellationToken cancellationToken
        )
        {
            var session = await real.BeginAsync(scope, options, cancellationToken);
            var isOfAMessage = scope.GetRequiredService<ITriggerContext>().MessageId is not null;
            return options.ReadOnly || isOfAMessage ? session : new Session(app, session);
        }
    }

    private sealed class Session(LostConnectionApp app, IUnitOfWorkSession real) : IUnitOfWorkSession
    {
        public ValueTask<Error?> FlushAsync(CancellationToken cancellationToken) => real.FlushAsync(cancellationToken);

        public ValueTask<T> RunPartAsync<T>(
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
            where T : IOutcome<T> => real.RunPartAsync(work, cancellationToken);

        public async ValueTask<Error?> CommitAsync(CancellationToken cancellationToken)
        {
            var error = await real.CommitAsync(cancellationToken);
            return Interlocked.Decrement(ref app._commitsLeft) == 0
                ? throw new TimeoutException("The answer of the commit was lost.")
                : error;
        }

        public ValueTask RollbackAsync(CancellationToken cancellationToken) => real.RollbackAsync(cancellationToken);

        public ValueTask DisposeAsync() => real.DisposeAsync();
    }
}
