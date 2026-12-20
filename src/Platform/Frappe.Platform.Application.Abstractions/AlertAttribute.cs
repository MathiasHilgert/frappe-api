namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Declares an alert of the module, on the class that owns the metric it watches. <c>just alerts</c> gathers the
/// alerts of every module into the Prometheus rules, in a group of the module. An alert says what it watches in
/// one of two ways: a counter that <see cref="Grows"/>, or a PromQL <see cref="Expression"/>.
/// </summary>
/// <param name="name">The name of the alert, which starts with <c>Frappe</c> and the module: <c>FrappeGeoAddressCapNear</c>.</param>
/// <param name="summary">What a person reads when it fires. It may use the labels: <c>{{ $labels.frappe_job_name }}</c>.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class AlertAttribute(string name, string summary) : Attribute
{
    public string Name { get; } = name;

    public string Summary { get; } = summary;

    /// <summary>
    /// The counter that fires the alert when it grows within the <see cref="Window"/>, by the name the code gives it:
    /// <c>frappe.geo.address.cap_near</c>. Its first increase counts too.
    /// </summary>
    public string? Grows { get; set; }

    /// <summary>The labels of the counter that tell one alert from another, by the name the code gives them.</summary>
    public string[] By { get; set; } = [];

    /// <summary>How far back a counter that <see cref="Grows"/> is looked at, as Prometheus writes a duration.</summary>
    public string Window { get; set; } = "15m";

    /// <summary>The PromQL expression that fires the alert, for what is not a counter that grows.</summary>
    public string? Expression { get; set; }

    /// <summary>How long the condition must hold before the alert fires, as Prometheus writes a duration.</summary>
    public string For { get; set; } = "0m";

    public AlertSeverity Severity { get; set; } = AlertSeverity.Ticket;
}
