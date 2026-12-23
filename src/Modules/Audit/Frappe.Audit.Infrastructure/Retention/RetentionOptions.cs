using System.ComponentModel.DataAnnotations;
using Frappe.Audit.Domain.Retention;

namespace Frappe.Audit.Infrastructure.Retention;

/// <summary>
/// How long the audit keeps each thing, for every tenant alike. A shorter time ends what is already over by it, and nothing
/// brings it back.
/// </summary>
internal sealed class RetentionOptions
{
    public const string Section = "Audit:Retention";

    private const string Least = "30.00:00:00";
    private const string Most = "36500.00:00:00";

    /// <summary>Changes and delicate reads.</summary>
    [Range(typeof(TimeSpan), Least, Most)]
    public TimeSpan Activity { get; set; } = TimeSpan.FromDays(730);

    /// <summary>Sessions and refusals.</summary>
    [Range(typeof(TimeSpan), Least, Most)]
    public TimeSpan Access { get; set; } = TimeSpan.FromDays(365);

    /// <summary>The address everything was done from, whatever its entry lasts. The privacy policy says it.</summary>
    [Range(typeof(TimeSpan), Least, Most)]
    public TimeSpan Address { get; set; } = TimeSpan.FromDays(90);

    /// <summary>The device everything was done from, whatever its entry lasts. The privacy policy says it.</summary>
    [Range(typeof(TimeSpan), Least, Most)]
    public TimeSpan Device { get; set; } = TimeSpan.FromDays(365);

    public RetentionPolicy ToPolicy() => new(Activity, Access, Address, Device);
}
