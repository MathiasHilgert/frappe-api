using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Webhooks;

/// <summary>A host that receives or processes webhooks refuses to start without a usable key.</summary>
internal sealed class WebhookOptionsValidator : IValidateOptions<WebhookOptions>
{
    public ValidateOptionsResult Validate(string? name, WebhookOptions options)
    {
        List<string> failures = [];
        if (string.IsNullOrWhiteSpace(options.CurrentKeyId))
            failures.Add($"{WebhookOptions.Section}:{nameof(options.CurrentKeyId)} is required.");
        else if (!options.Keys.ContainsKey(options.CurrentKeyId))
            failures.Add($"{WebhookOptions.Section}:Keys has no key '{options.CurrentKeyId}', the current one.");

        foreach (var (id, key) in options.Keys)
        {
            if (!WebhookPayloadProtector.IsKey(key))
                failures.Add($"{WebhookOptions.Section}:Keys:{id} must be 32 bytes in Base64.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
