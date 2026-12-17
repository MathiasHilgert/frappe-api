using System.ComponentModel.DataAnnotations;

namespace Frappe.Widgets.Infrastructure.Acme;

/// <summary>What the module needs to talk to Acme, the fictitious provider that inspects widgets.</summary>
internal sealed class AcmeOptions
{
    public const string Section = "Widgets:Acme";

    /// <summary>The secret Acme signs its webhooks with.</summary>
    [Required]
    public string WebhookSecret { get; set; } = string.Empty;
}
