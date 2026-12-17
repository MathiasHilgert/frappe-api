using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>A timeout the saga requested from itself. One that fires after the saga completed is dropped.</summary>
/// <typeparam name="T">The module-private message that says which wait ended.</typeparam>
public interface IHandlesTimeout<in T>
    where T : class, IInternalMessage
{
    ValueTask<Result> Timeout(T timeout, SagaContext context, CancellationToken cancellationToken);
}
