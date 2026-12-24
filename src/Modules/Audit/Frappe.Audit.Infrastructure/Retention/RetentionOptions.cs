using System.ComponentModel.DataAnnotations;
using Frappe.Audit.Domain.Retention;

namespace Frappe.Audit.Infrastructure.Retention;

/// <summary>
/// How long the audit keeps each thing, for every tenant alike. A shorter time ends what is already over by it, and nothing
/// brings it back.
/// </summary>
internal sealed class RetentionOptions : IValidatableObject
{
    public const string Section = "Audit:Retention";

    /// <summary>The database ends nothing younger.</summary>
    private const string Least = "30.00:00:00";

    /// <summary>An address is kept a week less than its entry, and that is not less than the least.</summary>
    private const string LeastOfAnEntry = "37.00:00:00";
    private const string Most = "36500.00:00:00";

    /// <summary>The last week of addresses of a month ends six days after it at most.</summary>
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    /// <summary>Changes and delicate reads.</summary>
    [Range(typeof(TimeSpan), LeastOfAnEntry, Most)]
    public TimeSpan Activity { get; set; } = TimeSpan.FromDays(730);

    /// <summary>Sessions and refusals.</summary>
    [Range(typeof(TimeSpan), LeastOfAnEntry, Most)]
    public TimeSpan Access { get; set; } = TimeSpan.FromDays(365);

    /// <summary>The address everything was done from, and a week less than its entry at most. The privacy policy says it.</summary>
    [Range(typeof(TimeSpan), Least, Most)]
    public TimeSpan Address { get; set; } = TimeSpan.FromDays(90);

    /// <summary>The device everything was done from, and no longer than its entry. The privacy policy says it.</summary>
    [Range(typeof(TimeSpan), Least, Most)]
    public TimeSpan Device { get; set; } = TimeSpan.FromDays(365);

    /// <summary>
    /// Only its entry says whose an address or a device is. One that outlived it could be taken out of the audit by nobody,
    /// also when that person asks to be erased.
    /// </summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var entry = Activity < Access ? Activity : Access;
        if (Device > entry)
            yield return new($"{nameof(Device)} is kept longer than the entries it is of.", [nameof(Device)]);

        if (Address > entry - Week)
        {
            yield return new(
                $"{nameof(Address)} is kept until less than a week before the entries it is of.",
                [nameof(Address)]
            );
        }
    }

    public RetentionPolicy ToPolicy() => new(Activity, Access, Address, Device);
}
