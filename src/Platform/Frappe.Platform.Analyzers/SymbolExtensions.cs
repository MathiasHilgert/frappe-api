using Microsoft.CodeAnalysis;

namespace Frappe.Platform.Analyzers;

internal static class SymbolExtensions
{
    public static bool Is(this ISymbol? symbol, ISymbol? other) =>
        symbol is not null && other is not null && SymbolEqualityComparer.Default.Equals(symbol, other);

    public static bool InheritsFrom(this INamedTypeSymbol? type, INamedTypeSymbol baseType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Is(baseType))
                return true;
        }

        return false;
    }

    public static bool Implements(this INamedTypeSymbol type, INamedTypeSymbol? genericInterface) =>
        genericInterface is not null
        && type.AllInterfaces.Any(candidate => candidate.OriginalDefinition.Is(genericInterface));

    public static bool HasAttribute(this ISymbol symbol, INamedTypeSymbol? attributeType) =>
        attributeType is not null
        && symbol.GetAttributes().Any(attribute => attribute.AttributeClass.Is(attributeType));

    public static bool HasPersonalData(this ITypeSymbol? type, INamedTypeSymbol personal) =>
        type is not null && type.HasAttribute(personal);

    public static Location LocationOf(this AttributeData attribute, ISymbol fallback) =>
        attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? fallback.Locations[0];
}
