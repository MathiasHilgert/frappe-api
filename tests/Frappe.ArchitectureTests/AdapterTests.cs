namespace Frappe.ArchitectureTests;

/// <summary>
/// A library that implements a platform capability is known to one assembly. Everything else, modules first, sees the
/// port, so replacing the library changes one project.
/// </summary>
public sealed class AdapterTests
{
    [Test]
    [Arguments("ZiggyCreatures.FusionCache", "Frappe.Platform.Caching")]
    [Arguments("StackExchange.Redis", "Frappe.Platform.Caching")]
    [Arguments("Microsoft.Extensions.Caching", "Frappe.Platform.Caching")]
    [Arguments("OpenFeature", "Frappe.Platform.FeatureFlags")]
    [Arguments("AWSSDK", "Frappe.Platform.Blobs")]
    [Arguments("Resend", "Frappe.Platform.Notifications")]
    [Arguments("PreMailer.Net", "Frappe.Platform.Notifications")]
    [Arguments("NSec.Cryptography", "Frappe.Identity.Infrastructure")]
    public async Task Library_IsReferencedOnlyByItsAdapter(string library, string adapter)
    {
        var users = FrappeAssemblies
            .All.Where(assembly =>
                assembly
                    .GetReferencedAssemblies()
                    .Any(reference =>
                        string.Equals(reference.Name, library, StringComparison.Ordinal)
                        || reference.Name!.StartsWith(library + ".", StringComparison.Ordinal)
                    )
            )
            .Select(assembly => assembly.GetName().Name!);

        await Assert.That(users.ToArray()).IsEquivalentTo([adapter]);
    }
}
