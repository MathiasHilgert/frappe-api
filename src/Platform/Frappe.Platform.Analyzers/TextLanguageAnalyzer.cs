using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// The class the build makes of a <c>.resx</c> file reads its texts in the language of the server. It is there to name
/// them: whoever reads one says in which language.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TextLanguageAnalyzer : FrappeAnalyzer
{
    private const string Generator = "Microsoft.Build.Tasks.StronglyTypedResourceBuilder";
    private const string GeneratedCode = "System.CodeDom.Compiler.GeneratedCodeAttribute";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.TextInTheLanguageOfTheServer];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var generatedCode = start.Compilation.GetTypeByMetadataName(GeneratedCode);
        if (generatedCode is null)
            return;

        start.RegisterOperationAction(
            context =>
            {
                var property = ((IPropertyReferenceOperation)context.Operation).Property;
                if (
                    property is not { IsStatic: true, Type.SpecialType: SpecialType.System_String }
                    || context.Operation.Parent is INameOfOperation
                    || !IsOfTexts(property.ContainingType, generatedCode)
                )
                    return;

                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.TextInTheLanguageOfTheServer,
                        context.Operation.Syntax.GetLocation(),
                        property.ContainingType.Name,
                        property.Name
                    )
                );
            },
            OperationKind.PropertyReference
        );
    }

    private static bool IsOfTexts(INamedTypeSymbol type, INamedTypeSymbol generatedCode) =>
        type.GetAttributes()
            .Any(attribute =>
                SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, generatedCode)
                && attribute.ConstructorArguments.FirstOrDefault().Value is Generator
            );
}
