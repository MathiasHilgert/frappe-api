using Frappe.Platform.Primitives;

namespace Frappe.Platform.Http;

/// <summary>Marks a global endpoint whose work belongs to a tenant the server finds, and says who finds it.</summary>
public sealed class FoundTenantMetadata
{
    private readonly Func<object, TenantClue, CancellationToken, ValueTask<Result<Guid>>> _find;

    private FoundTenantMetadata(Type port, Func<object, TenantClue, CancellationToken, ValueTask<Result<Guid>>> find)
    {
        Port = port;
        _find = find;
    }

    /// <summary>The port of the module that knows. The host resolves it.</summary>
    internal Type Port { get; }

    internal static FoundTenantMetadata Of<TPort>(
        Func<TPort, TenantClue, CancellationToken, ValueTask<Result<Guid>>> find
    )
        where TPort : notnull => new(typeof(TPort), (port, clue, token) => find((TPort)port, clue, token));

    internal ValueTask<Result<Guid>> FindAsync(object port, TenantClue clue, CancellationToken cancellationToken) =>
        _find(port, clue, cancellationToken);
}
