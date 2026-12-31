using System.Reflection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>An assembly that shows a module only some types, so one wrong endpoint does not reach every test.</summary>
internal sealed class OnlyTheseTypes(params Type[] types) : Assembly
{
    public override Type[] GetTypes() => types;

    public override string[] GetManifestResourceNames() => [];
}
