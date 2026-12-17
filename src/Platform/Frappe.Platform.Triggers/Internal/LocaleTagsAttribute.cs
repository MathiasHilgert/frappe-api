using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>A BCP-47 tag, or a list of them.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class LocaleTagsAttribute()
    : ValidationAttribute("{0} must hold BCP-47 locale tags, such as 'es' or 'es-AR'.")
{
    public override bool IsValid(object? value) =>
        value switch
        {
            string tag => Locale.TryCreate(tag, out _),
            IEnumerable<string> tags => tags.All(tag => Locale.TryCreate(tag, out _)),
            _ => false,
        };
}
