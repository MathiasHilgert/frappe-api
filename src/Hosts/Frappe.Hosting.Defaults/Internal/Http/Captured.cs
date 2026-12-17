using Frappe.Platform.Triggers;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>What an idempotent endpoint returned, and the response built from it before the commit.</summary>
internal sealed record Captured(object? Original, IdempotentResponse Response);
