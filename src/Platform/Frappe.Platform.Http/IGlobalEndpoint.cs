namespace Frappe.Platform.Http;

/// <summary>
/// An endpoint that belongs to no tenant: for data every business reads the same, <c>/v1/countries</c>, or for what is
/// the caller's own, <c>/v1/me</c>. Its route is relative to the version, and its use case is <c>[Public]</c> or
/// <c>[Self]</c>, because a permission is granted inside a tenant. It runs with no tenant, unless it says that its work
/// belongs to one the server finds: <see cref="EndpointConventionExtensions.WorksInFoundTenant"/>. An endpoint that does
/// not say it is global is mapped below the tenant.
/// </summary>
public interface IGlobalEndpoint : IEndpoint;
