namespace Frappe.Platform.Http;

/// <summary>The named rate-limit policies of the Api host. An endpoint without a name gets the default one.</summary>
public static class RateLimitPolicies
{
    public const string Default = "default";

    /// <summary>For authentication endpoints and anything else worth guessing at.</summary>
    public const string Strict = "strict";

    /// <summary>
    /// For endpoints that send a mail to whatever address they are given. It is apart from <see cref="Strict"/>, so
    /// that whoever asks for many mails keeps nobody of the same place from signing in.
    /// </summary>
    public const string Mail = "mail";

    /// <summary>For endpoints that ask a provider that bills each call, or that answers so many a day.</summary>
    public const string Metered = "metered";
}
