using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal.Identity;

/// <summary>The made-up sessions of development never run anywhere but in Development.</summary>
internal sealed class DevelopmentOptionsValidator(IHostEnvironment environment) : IValidateOptions<DevelopmentOptions>
{
    public ValidateOptionsResult Validate(string? name, DevelopmentOptions options)
    {
        if (environment.IsDevelopment() || !options.Authentication)
            return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(
            $"{DevelopmentOptions.Section}:{nameof(options.Authentication)} is allowed only in Development."
        );
    }
}
