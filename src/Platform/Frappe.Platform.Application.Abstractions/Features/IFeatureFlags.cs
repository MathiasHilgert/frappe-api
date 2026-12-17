namespace Frappe.Platform.Application.Abstractions.Features;

/// <summary>
/// Whether the tenant of the current work has a feature. A flag nobody set is off, and so is every flag while they
/// cannot be read: a feature is only ever turned on on purpose. A flag decides what is offered, never who may do
/// it; that is what permissions are for.
/// </summary>
public interface IFeatureFlags
{
    ValueTask<bool> IsEnabledAsync(FeatureFlag flag, CancellationToken cancellationToken);
}
