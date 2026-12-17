namespace Frappe.Platform.Http;

/// <summary>The named rate-limit policies of the Api host. An endpoint without a name gets the default one.</summary>
public static class RateLimitPolicies
{
    public const string Default = "default";

    /// <summary>For authentication endpoints and anything else worth guessing at.</summary>
    public const string Strict = "strict";
}
