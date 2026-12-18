namespace Frappe.Platform.Dependencies;

/// <summary>How the gateways of the modules are called, beyond what every outside call gets by default.</summary>
public sealed class GatewayCalls
{
    /// <summary>
    /// The clients that are asked once per call: nothing asks them again on its own. Named by a module with
    /// <see cref="GatewayModuleBuilderExtensions.AskOnce{TPort}"/>, applied by the host.
    /// </summary>
    public ISet<string> AskedOnce { get; } = new HashSet<string>(StringComparer.Ordinal);
}
