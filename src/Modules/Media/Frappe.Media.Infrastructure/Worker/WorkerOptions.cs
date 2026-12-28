using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Dependencies;

namespace Frappe.Media.Infrastructure.Worker;

/// <summary>How the Worker of pictures is reached: deploy/cloudflare/pictures.</summary>
internal sealed class WorkerOptions : GatewayOptions, IValidatableObject
{
    public const string Section = "Media:Worker";

    /// <summary>
    /// What says that a call is ours. It travels in a header, so it holds no space and no line break: a secret read from a
    /// file often ends in one.
    /// </summary>
    [Required]
    [RegularExpression(@"^[\x21-\x7E]{16,}$", ErrorMessage = "The secret takes 16 letters or more, and no space.")]
    public string Secret { get; set; } = string.Empty;

    /// <summary>How long one call waits.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:02:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The secret and addresses that open files travel there.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!SafeAddress.IsSafe(BaseAddress))
            yield return new(SafeAddress.Rule, [nameof(BaseAddress)]);
    }
}
