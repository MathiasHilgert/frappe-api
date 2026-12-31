using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>
/// A commit of the Api fails with an error, as when somebody else changed the same thing first. Only those of the Api
/// are counted: what the runtime commits in the background would take the place of the one a test means.
/// </summary>
public sealed class UnsavedApp : IdentityApp
{
    public const string NotSavedCode = "identity.test_write.not_saved";

    private static readonly Error NotSaved = Error.Conflict(NotSavedCode, "Somebody else changed it first.");

    private int _commitsLeft;

    /// <summary>A commit is not made, and whoever asked for it is told.</summary>
    /// <param name="commit">Which one, counting from now.</param>
    public void Refuse(int commit) => Volatile.Write(ref _commitsLeft, commit);

    protected override void ConfigureApi(IServiceCollection services)
    {
        base.ConfigureApi(services);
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

    private sealed class Factory(UnsavedApp app, IUnitOfWorkFactory real) : IUnitOfWorkFactory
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

    private sealed class Session(UnsavedApp app, IUnitOfWorkSession real) : IUnitOfWorkSession
    {
        public ValueTask<Error?> FlushAsync(CancellationToken cancellationToken) => real.FlushAsync(cancellationToken);

        public ValueTask<T> RunPartAsync<T>(
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
            where T : IOutcome<T> => real.RunPartAsync(work, cancellationToken);

        public async ValueTask<Error?> CommitAsync(CancellationToken cancellationToken) =>
            Interlocked.Decrement(ref app._commitsLeft) == 0 ? NotSaved : await real.CommitAsync(cancellationToken);

        public ValueTask RollbackAsync(CancellationToken cancellationToken) => real.RollbackAsync(cancellationToken);

        public ValueTask DisposeAsync() => real.DisposeAsync();
    }
}
