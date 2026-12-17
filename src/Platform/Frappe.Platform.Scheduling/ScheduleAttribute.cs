namespace Frappe.Platform.Scheduling;

/// <summary>When a job fires: a Quartz cron expression of six fields, seconds first, in UTC.</summary>
/// <param name="cron">For example <c>0 */5 * * * ?</c>, every five minutes.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ScheduleAttribute(string cron) : Attribute
{
    public string Cron { get; } = cron;
}
