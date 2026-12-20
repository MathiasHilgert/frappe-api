using System.ComponentModel.DataAnnotations;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>Every trusted proxy is one address or one network: <c>10.0.0.7</c>, <c>10.0.0.0/8</c>.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class TrustedProxiesAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var invalid = (value as IEnumerable<string> ?? []).FirstOrDefault(proxy =>
            !TrustedProxy.TryParse(proxy, out _)
        );
        if (invalid is null)
            return ValidationResult.Success;

        return new ValidationResult(
            $"'{invalid}' is neither an address nor a network. Api:TrustedProxies lists proxies such as 10.0.0.7 or 10.0.0.0/8.",
            [validationContext.MemberName ?? nameof(ApiOptions.TrustedProxies)]
        );
    }
}
