namespace Frappe.Platform.Triggers;

/// <summary>A response as it is stored under an idempotency key and replayed.</summary>
/// <param name="StatusCode">The HTTP status.</param>
/// <param name="Headers">The headers that describe the body or point at the result.</param>
/// <param name="Body">The body, byte for byte.</param>
public sealed record IdempotentResponse(
    int StatusCode,
    IReadOnlyDictionary<string, string> Headers,
    ReadOnlyMemory<byte> Body
);
