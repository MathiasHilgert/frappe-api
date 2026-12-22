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

    /// <summary>A commit that writes lands, and whoever asked for it never hears of it.</summary>
    /// <param name="commit">Which one, counting from now.</param>
    public void LoseTheAnswerOf(int commit) => Volatile.Write(ref _commitsLeft, commit);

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
            return options.ReadOnly ? session : new Session(app, session);
        }
    }

    private sealed class Session(LostConnectionApp app, IUnitOfWorkSession real) : IUnitOfWorkSession
    {
        public ValueTask<Error?> FlushAsync(CancellationToken cancellationToken) => real.FlushAsync(cancellationToken);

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
