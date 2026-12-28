namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// What a person is in a tenant, as the module that keeps the members read it for this request. Only that module knows
/// what is inside: the platform carries it from <see cref="IAuthorizer.FindMembershipAsync"/> to
/// <see cref="IAuthorizer.IsAllowed"/>.
/// </summary>
public abstract record Membership;
