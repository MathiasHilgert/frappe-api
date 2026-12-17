using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A command is declared with value objects and typed ids, so a handler never receives a value nobody checked.
/// Enums, booleans and dates have no invalid values worth a type, and a record of the domain is built from value
/// objects itself.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandPropertyAnalyzer : FrappeAnalyzer
{
    private static readonly ImmutableHashSet<string> Allowed = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.DateTimeOffset",
        "System.DateOnly",
        "System.TimeOnly",
        "System.TimeSpan"
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.RawCommandProperty];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var command = start.Compilation.GetTypeByMetadataName(KnownTypes.Command);
        var valueObject = start.Compilation.GetTypeByMetadataName(KnownTypes.ValueObject);
        var entity = start.Compilation.GetTypeByMetadataName(KnownTypes.Entity);
        if (command is null)
            return;

        start.RegisterSymbolAction(
            context =>
            {
                var type = (INamedTypeSymbol)context.Symbol;
                if (type.TypeKind == TypeKind.Interface || !type.Implements(command))
                    return;

                var raw = type.GetMembers()
                    .OfType<IPropertySymbol>()
                    .Where(property =>
                        property is { IsStatic: false, DeclaredAccessibility: Accessibility.Public }
                        && !IsAllowed(property.Type, valueObject, entity)
                    );
                foreach (var property in raw)
                {
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Descriptors.RawCommandProperty,
                            property.Locations[0],
                            type.Name,
                            property.Name,
                            property.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                        )
                    );
                }
            },
            SymbolKind.NamedType
        );
    }

    private static bool IsAllowed(ITypeSymbol type, INamedTypeSymbol? valueObject, INamedTypeSymbol? entity)
    {
        if (type.TypeKind == TypeKind.Enum || type.SpecialType == SpecialType.System_Boolean)
            return true;

        if (type is not INamedTypeSymbol named)
            return false;

        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return IsAllowed(named.TypeArguments[0], valueObject, entity);

        if (named.Implements(valueObject) || Allowed.Contains(named.ToDisplayString()))
            return true;

        if (named.TypeKind == TypeKind.Interface)
            return IsCollection(named) && IsAllowed(named.TypeArguments[0], valueObject, entity);

        return named.ContainingAssembly.Name.EndsWith(".Domain", StringComparison.Ordinal) && !IsEntity(named, entity);
    }

    private static bool IsCollection(INamedTypeSymbol type) =>
        type.TypeArguments.Length == 1
        && string.Equals(
            type.ContainingNamespace.ToDisplayString(),
            "System.Collections.Generic",
            StringComparison.Ordinal
        );

    private static bool IsEntity(INamedTypeSymbol type, INamedTypeSymbol? entity)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.Is(entity))
                return true;
        }

        return false;
    }
}
