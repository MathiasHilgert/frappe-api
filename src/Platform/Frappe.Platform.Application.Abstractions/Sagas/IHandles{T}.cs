using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>A message that advances a saga already started. For an unknown or completed saga it is dropped.</summary>
/// <typeparam name="T">An integration event or a module-private message.</typeparam>
public interface IHandles<in T>
    where T : class
{
    ValueTask<Result> Handle(T message, SagaContext context, CancellationToken cancellationToken);
}
