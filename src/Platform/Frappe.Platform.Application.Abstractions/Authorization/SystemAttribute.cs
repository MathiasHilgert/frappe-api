namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>In-process only: facades, subscribers, jobs and sagas. Never dispatched by an endpoint.</summary>
public sealed class SystemAttribute : PolicyAttribute;
