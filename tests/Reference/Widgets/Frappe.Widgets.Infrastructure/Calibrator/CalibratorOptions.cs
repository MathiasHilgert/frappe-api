using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Dependencies;

namespace Frappe.Widgets.Infrastructure.Calibrator;

/// <summary>What the module needs to talk to the fictitious provider that calibrates widgets.</summary>
internal sealed class CalibratorOptions : GatewayOptions
{
    public const string Section = "Widgets:Calibrator";

    [Required]
    public string ApiKey { get; set; } = string.Empty;
}
