using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal.Identity;

/// <summary>The development stand-ins never run anywhere but in Development.</summary>
internal sealed class DevelopmentOptionsValidator(IHostEnvironment environment) : IValidateOptions<DevelopmentOptions>
{
    public ValidateOptionsResult Validate(string? name, DevelopmentOptions options)
    {
        if (environment.IsDevelopment())
            return ValidateOptionsResult.Success;

        List<string> failures = [];
        if (options.Authentication)
            failures.Add(
                $"{DevelopmentOptions.Section}:{nameof(options.Authentication)} is allowed only in Development."
            );
        if (options.AllowAll)
            failures.Add($"{DevelopmentOptions.Section}:{nameof(options.AllowAll)} is allowed only in Development.");
        if (options.Tenants.Count > 0)
            failures.Add($"{DevelopmentOptions.Section}:{nameof(options.Tenants)} is allowed only in Development.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
