using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers;

/// <summary>What the build tells the analyzers about the project they run on: whether it is test code, and which module it belongs to.</summary>
internal static class FrappeBuild
{
    private static readonly Regex ApplicationAssembly = new(
        @"^Frappe\.(?<module>[A-Za-z_][A-Za-z0-9_]*)\.Application$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        System.TimeSpan.FromSeconds(1));

    private static readonly Regex InfrastructureAssembly = new(
        @"^Frappe\.(?<module>[A-Za-z_][A-Za-z0-9_]*)\.Infrastructure$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        System.TimeSpan.FromSeconds(1));

    /// <summary>Whether the project is test code: the build property FrappeTestCode (Directory.Build.props) is true.</summary>
    public static bool IsTestCode(AnalyzerConfigOptions options) =>
        options.TryGetValue("build_property.FrappeTestCode", out var value)
        && string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>The module <c>M</c> of an assembly named <c>Frappe.M.Application</c>; null for any other assembly.</summary>
    public static string? ApplicationModuleOf(string? assemblyName)
    {
        var match = ApplicationAssembly.Match(assemblyName ?? string.Empty);
        return match.Success ? match.Groups["module"].Value : null;
    }

    /// <summary>The module <c>M</c> of an assembly named <c>Frappe.M.Infrastructure</c>; null for any other assembly.</summary>
    public static string? InfrastructureModuleOf(string? assemblyName)
    {
        var match = InfrastructureAssembly.Match(assemblyName ?? string.Empty);
        return match.Success ? match.Groups["module"].Value : null;
    }

    /// <summary>Whether the assembly is an Api project: its name ends with <c>.Api</c>.</summary>
    public static bool IsApi(string? assemblyName) =>
        assemblyName?.EndsWith(".Api", System.StringComparison.Ordinal) == true;
}
