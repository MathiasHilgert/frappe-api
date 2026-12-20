using System.Diagnostics.Metrics;
using Frappe.Geo.Application.Addresses;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Geo.Application;

/// <summary>The module's own metrics, and the alerts on them.</summary>
// Each call to an address provider past 80% of its daily cap counts once: at 100% the provider is skipped.
[Alert(
    "FrappeGeoAddressCapNear",
    "Address {{ $labels.frappe_geo_address_operation }} calls passed 80% of a provider's daily cap.",
    Grows = CapNear,
    By = [Operation],
    Window = "1h"
)]
internal static class GeoTelemetry
{
    public const string MeterName = "Frappe.Geo";

    /// <summary>The share of a provider's daily cap from which each call counts as near it.</summary>
    public const double NearCap = 0.8;

    private const string CapNear = "frappe.geo.address.cap_near";
    private const string Operation = "frappe.geo.address.operation";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> AddressRequests = Meter.CreateCounter<long>(
        "frappe.geo.address.requests",
        description: "Requests for address suggestions and resolutions, by operation and outcome."
    );

    private static readonly Counter<long> AddressCapNear = Meter.CreateCounter<long>(
        CapNear,
        description: "Calls to an address provider made past 80% of its daily cap. Alert when it grows."
    );

    public static void Requested(AddressOperation operation, AddressOutcome outcome) =>
        AddressRequests.Add(
            1,
            new(Operation, operation.ToString()),
            new("frappe.geo.address.outcome", outcome.ToString())
        );

    public static void NearItsCap(AddressOperation operation) =>
        AddressCapNear.Add(1, new KeyValuePair<string, object?>(Operation, operation.ToString()));
}
