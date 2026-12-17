using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Frappe.ArchitectureTests;

/// <summary>What the code of an assembly mentions, method bodies included, read from its metadata.</summary>
internal static class References
{
    /// <summary>The full name of every type of another assembly that the code uses.</summary>
    public static IReadOnlyList<string> Types(Assembly assembly) =>
        Read(assembly, metadata =>
            metadata.TypeReferences.Select(handle =>
            {
                var type = metadata.GetTypeReference(handle);
                return Name(metadata, type);
            })
        );

    /// <summary>The members of one type of another assembly that the code uses.</summary>
    public static IReadOnlyList<string> Members(Assembly assembly, string type) =>
        Read(assembly, metadata =>
            metadata
                .MemberReferences.Select(metadata.GetMemberReference)
                .Where(member =>
                    member.Parent.Kind == HandleKind.TypeReference
                    && string.Equals(
                        Name(metadata, metadata.GetTypeReference((TypeReferenceHandle)member.Parent)),
                        type,
                        StringComparison.Ordinal
                    )
                )
                .Select(member => metadata.GetString(member.Name))
        );

    private static string Name(MetadataReader metadata, TypeReference type) =>
        $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}";

    private static string[] Read(Assembly assembly, Func<MetadataReader, IEnumerable<string>> read)
    {
        using var file = File.OpenRead(assembly.Location);
        using PEReader image = new(file);
        return [.. read(image.GetMetadataReader()).Distinct(StringComparer.Ordinal)];
    }
}
