namespace Frappe.Platform.Http;

/// <summary>Marks an endpoint that requires the <c>Idempotency-Key</c> header.</summary>
public sealed class IdempotencyMetadata
{
    public const string Header = "Idempotency-Key";

    public const int MaxKeyLength = 255;

    private IdempotencyMetadata() { }

    public static IdempotencyMetadata Instance { get; } = new();
}
