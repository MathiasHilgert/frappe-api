using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Webhooks;

/// <summary>What a provider's payload means to the module: a message for one tenant, nothing, or a refusal.</summary>
public sealed class WebhookTranslation
{
    private WebhookTranslation(TenantId? tenant, IInternalMessage? message, string? refusal)
    {
        Tenant = tenant;
        Message = message;
        Refusal = refusal;
    }

    /// <summary>The module has no interest in this kind of notification: its payload is deleted and nothing happens.</summary>
    public static WebhookTranslation Ignored { get; } = new(tenant: null, message: null, refusal: null);

    public TenantId? Tenant { get; }

    public IInternalMessage? Message { get; }

    /// <summary>Why the payload cannot be understood; <see langword="null"/> when it was.</summary>
    public string? Refusal { get; }

    /// <summary>
    /// A module-private message for the tenant named by the external reference the module once sent to the
    /// provider.
    /// </summary>
    public static WebhookTranslation For(TenantId tenant, IInternalMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (tenant.Value == Guid.Empty)
            throw new ArgumentException("A webhook belongs to a tenant.", nameof(tenant));

        return new WebhookTranslation(tenant, message, refusal: null);
    }

    /// <summary>
    /// The payload makes no sense. Reading it again would not help, so it is kept, encrypted, for someone to look
    /// at, and never retried.
    /// </summary>
    public static WebhookTranslation Refused(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new WebhookTranslation(tenant: null, message: null, reason);
    }
}
