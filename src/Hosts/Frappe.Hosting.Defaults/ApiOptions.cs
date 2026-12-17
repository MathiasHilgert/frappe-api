using System.ComponentModel.DataAnnotations;
using Frappe.Hosting.Defaults.Internal;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults;

/// <summary>The HTTP edge of the Api host.</summary>
public sealed class ApiOptions
{
    public const string Section = "Api";

    /// <summary>
    /// The origins browsers may call the Api from, per environment: <c>https://app.example.com</c>. Never a
    /// wildcard; empty means no cross-origin caller at all.
    /// </summary>
    [ExplicitOrigins]
    public IList<string> AllowedOrigins { get; } = [];

    /// <summary>The largest request body accepted, in bytes. Files never pass through the Api.</summary>
    [Range(1, 104_857_600)]
    public long MaxRequestBodyBytes { get; set; } = 1_048_576;

    /// <summary>The limit of every endpoint that names no other policy.</summary>
    [ValidateObjectMembers]
    public RateLimitOptions DefaultRateLimit { get; set; } = new() { PermitLimit = 300 };

    /// <summary>The limit of authentication endpoints.</summary>
    [ValidateObjectMembers]
    public RateLimitOptions StrictRateLimit { get; set; } = new() { PermitLimit = 10 };
}
