namespace Frappe.Hosts.IntegrationTests.Routes;

/// <summary>Where an endpoint of the tests is mapped.</summary>
internal interface IRoute
{
    static abstract string Pattern { get; }
}
