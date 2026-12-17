using System.ComponentModel.DataAnnotations;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>Every origin is one explicit scheme and host: no wildcard, no path.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ExplicitOriginsAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var invalid = (value as IEnumerable<string> ?? []).FirstOrDefault(origin => !IsExplicit(origin));
        if (invalid is null)
            return ValidationResult.Success;

        return new ValidationResult(
            $"'{invalid}' is not an explicit origin. Api:AllowedOrigins lists origins such as https://app.example.com, never a wildcard.",
            [validationContext.MemberName ?? nameof(ApiOptions.AllowedOrigins)]
        );
    }

    private static bool IsExplicit(string origin) =>
        !origin.Contains('*', StringComparison.Ordinal)
        && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && uri.Scheme is "https" or "http"
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase);
}
