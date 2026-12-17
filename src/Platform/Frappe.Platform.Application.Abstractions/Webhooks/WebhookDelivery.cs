namespace Frappe.Platform.Application.Abstractions.Webhooks;

/// <summary>A webhook as it arrived: nothing in it is trusted yet.</summary>
/// <param name="Headers">The request headers, by case-insensitive name.</param>
/// <param name="Body">The raw body, byte for byte: a signature covers exactly these bytes.</param>
public sealed record WebhookDelivery(IReadOnlyDictionary<string, string> Headers, ReadOnlyMemory<byte> Body);
