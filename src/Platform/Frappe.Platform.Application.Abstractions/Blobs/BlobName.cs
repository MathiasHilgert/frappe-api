using System.Text.RegularExpressions;

namespace Frappe.Platform.Application.Abstractions.Blobs;

/// <summary>
/// The name of a blob inside its tenant: the module and whatever identifies it, as in
/// <c>widgets/photos/0193b3a0</c>. The platform puts the tenant in front of it, so a module never sees one.
/// </summary>
public sealed partial record BlobName
{
    private const int MaxLength = 512;

    private BlobName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Builds a name. A segment is an id or a word, never text a caller wrote.</summary>
    public static BlobName Of(string module, params IReadOnlyList<string> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var value = string.Join('/', segments.Prepend(module));
        return segments.Count > 0 && value.Length <= MaxLength && segments.Prepend(module).All(Segment().IsMatch)
            ? new BlobName(value)
            : throw new ArgumentException($"'{value}' is not the name of a blob.", nameof(segments));
    }

    public override string ToString() => Value;

    // No dot first: neither "." nor ".." is ever a segment.
    [GeneratedRegex(
        @"^[A-Za-z0-9_-][A-Za-z0-9._-]*\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Segment();
}
