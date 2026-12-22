using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Dependencies;

namespace Frappe.Identity.Infrastructure.Passwords;

/// <summary>How the service of leaked passwords is reached. It needs no key.</summary>
internal sealed class LeakedPasswordsOptions : GatewayOptions
{
    public const string Section = "Identity:LeakedPasswords";

    /// <summary>How long to wait for it. Somebody is registering, and goes on without the answer.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:00:10")]
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(2);
}
