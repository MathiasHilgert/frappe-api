using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Dependencies;

/// <summary>What every gateway to an external provider is configured with. An adapter adds its own settings.</summary>
public abstract class GatewayOptions
{
    /// <summary>The provider's address, ending in a slash.</summary>
    [Required]
    public Uri? BaseAddress { get; set; }

    /// <summary>The path the health check asks for. Any answer but a server error means the provider is up.</summary>
    [Required]
    public string HealthPath { get; set; } = "./";
}
