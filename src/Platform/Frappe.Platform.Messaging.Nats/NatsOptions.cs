using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Messaging.Nats;

/// <summary>How a host reaches NATS: TLS and one NKey credential per host, in every environment.</summary>
public sealed class NatsOptions
{
    public const string Section = "Nats";

    /// <summary>The server addresses, comma-separated: <c>nats://a:4222,nats://b:4222</c>.</summary>
    [Required]
    public string Servers { get; set; } = string.Empty;

    /// <summary>The seed of the host's NKey. The public key the server knows is derived from it.</summary>
    public string? Seed { get; set; }

    /// <summary>Whether the connection must be encrypted. Only a test that owns its server turns this off.</summary>
    public bool RequireTls { get; set; } = true;

    /// <summary>The certificate authority that signed the server's certificate, when it is not a public one.</summary>
    public string? CaFile { get; set; }
}
