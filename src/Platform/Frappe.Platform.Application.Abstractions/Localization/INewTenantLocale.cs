using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>
/// For the work a tenant is born in. Its language was looked up before there was one, so the run began in the platform's:
/// whoever gives it one says so here, and its answer is in the language that every later one will be in.
/// </summary>
public interface INewTenantLocale
{
    /// <summary>From now on the run is in the language of the tenant, unless its caller asked for another.</summary>
    /// <param name="tenant">The language the tenant writes in.</param>
    void Settle(Locale tenant);
}
