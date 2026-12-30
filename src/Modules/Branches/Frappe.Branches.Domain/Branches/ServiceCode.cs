using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

/// <summary>A way of serving as people write it: <c>eatIn</c>, <c>pickup</c> or <c>delivery</c>.</summary>
internal static class ServiceCode
{
    public const string UnknownCode = "branches.service.unknown";

    private static readonly Dictionary<string, Service> Services = new(StringComparer.Ordinal)
    {
        ["eatIn"] = Service.EatIn,
        ["pickup"] = Service.Pickup,
        ["delivery"] = Service.Delivery,
    };

    public static Error Unknown =>
        Error.Validation(UnknownCode, $"A branch serves in these ways: {string.Join(", ", Services.Keys)}.");

    public static string Of(Service service) => Services.First(one => one.Value == service).Key;

    public static Result<Service> Create(string? value) =>
        value is not null && Services.TryGetValue(value, out var service) ? service : Unknown;
}
