namespace Frappe.Platform.Http;

/// <summary>
/// An endpoint that belongs to no tenant, for data every business reads the same: <c>/v1/countries</c>. Its route is
/// relative to the version, it runs with no tenant, and its use case is <c>[Public]</c>, because a permission is
/// granted inside a tenant. An endpoint that does not say it is mapped below the tenant.
/// </summary>
public interface IGlobalEndpoint : IEndpoint;
