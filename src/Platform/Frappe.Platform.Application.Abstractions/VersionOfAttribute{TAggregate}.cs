using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions;

/// <inheritdoc cref="VersionOfAttribute"/>
/// <typeparam name="TAggregate">The aggregate the caller read.</typeparam>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class VersionOfAttribute<TAggregate>() : VersionOfAttribute(typeof(TAggregate))
    where TAggregate : IAggregateRoot;
