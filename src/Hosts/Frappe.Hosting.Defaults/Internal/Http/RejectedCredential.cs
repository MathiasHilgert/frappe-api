namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Set on a request whose credential nobody accepted.</summary>
internal sealed class RejectedCredential
{
    public static readonly RejectedCredential Instance = new();

    private RejectedCredential() { }
}
