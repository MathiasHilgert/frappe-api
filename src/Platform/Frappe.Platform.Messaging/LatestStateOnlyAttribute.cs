namespace Frappe.Platform.Messaging;

/// <summary>
/// For a subscriber of snapshot-style events only: a message whose aggregate version is strictly lower than the
/// highest one this consumer has processed is dropped before the handler runs. Never use it for facts that must
/// all be processed.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class LatestStateOnlyAttribute : Attribute;
