namespace Frappe.Media.Infrastructure.Worker;

/// <summary>What the Worker answers. It never leaves this adapter.</summary>
internal sealed record WorkerAnswer(string? Status, string? Inline, string? Reason);
