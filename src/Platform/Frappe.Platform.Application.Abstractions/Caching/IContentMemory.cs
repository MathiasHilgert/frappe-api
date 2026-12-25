namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>
/// Remembers for a while what was dear to work out from a content, for every tenant: the same content gives the same
/// value, whoever has it. It is the exception to <see cref="ICache"/>, where the work of a tenant keeps nothing the others
/// read, and it is safe only because of its key. Never remember here what depends on a tenant, a person or a permission,
/// nor anything personal. It only ever saves work: when it is down nothing is remembered, and nobody fails.
/// </summary>
public interface IContentMemory
{
    /// <summary>What was remembered; <see langword="null"/> when there is nothing.</summary>
    /// <typeparam name="T">An immutable type that survives JSON.</typeparam>
    ValueTask<T?> RecallAsync<T>(ContentKey key, CancellationToken cancellationToken)
        where T : class;

    /// <summary>Remembers a value.</summary>
    /// <typeparam name="T">An immutable type that survives JSON.</typeparam>
    ValueTask RememberAsync<T>(ContentKey key, T value, TimeSpan lifetime, CancellationToken cancellationToken)
        where T : class;
}
