using System.Text.RegularExpressions;

namespace Frappe.Platform.Application.Abstractions.Features;

/// <summary>
/// The name of a feature a tenant can have on or off: <c>widgets.photo-uploads</c>. A module declares each of its
/// flags once, as a constant of the code that asks for it.
/// </summary>
public sealed partial record FeatureFlag
{
    public FeatureFlag(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!Grammar().IsMatch(name))
        {
            throw new ArgumentException(
                $"The flag '{name}' must be its module and a kebab-case feature: 'widgets.photo-uploads'.",
                nameof(name)
            );
        }

        Name = name;
    }

    public string Name { get; }

    public override string ToString() => Name;

    [GeneratedRegex(
        @"^[a-z][a-z0-9]*\.[a-z][a-z0-9]*(-[a-z0-9]+)*\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Grammar();
}
