using Frappe.Platform.Domain;

namespace Frappe.Platform.Messaging.Tests;

internal readonly record struct ProbeId(Guid Value) : IValueObject<Guid>;
