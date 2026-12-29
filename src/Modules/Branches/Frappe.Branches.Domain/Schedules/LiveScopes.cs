using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Schedules;

internal static class LiveScopes
{
    /// <summary>The way of serving, or none for the whole branch.</summary>
    public static Service? AsService(this LiveScope scope) =>
        scope switch
        {
            LiveScope.All => null,
            LiveScope.EatIn => Service.EatIn,
            LiveScope.Pickup => Service.Pickup,
            LiveScope.Delivery => Service.Delivery,
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "It is of no way of serving."),
        };

    public static LiveScope ScopeOf(Service? service) =>
        service switch
        {
            null => LiveScope.All,
            Service.EatIn => LiveScope.EatIn,
            Service.Pickup => LiveScope.Pickup,
            Service.Delivery => LiveScope.Delivery,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, "It has no scope."),
        };
}
