using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Reads and edits C# by its syntax, not by its text, so an edit lands in the right place whatever the developer has
/// changed around it. Everything else in the file stays as it was, down to the last space.
/// </summary>
internal static class CodeFile
{
    /// <summary>Writes a file from its parts, with the directives in the order the formatter keeps.</summary>
    public static string Write(string @namespace, IEnumerable<string> usings, string body)
    {
        var plain = usings
            .Distinct(StringComparer.Ordinal)
            .Where(name => !IsInside(@namespace, name))
            .OrderBy(name => name.Contains('=', StringComparison.Ordinal))
            .ThenBy(name => !IsSystem(name))
            .ThenBy(name => name, StringComparer.Ordinal)
            .Select(name => $"using {name};\n");
        var header = string.Concat(plain);
        return $"{header}{(header.Length == 0 ? string.Empty : "\n")}namespace {@namespace};\n\n{body.Trim()}\n";
    }

    public static string AddUsing(string code, string name)
    {
        var root = Parse(code);
        if (root.Usings.Any(directive => string.Equals(directive.Name?.ToString(), name, StringComparison.Ordinal)))
            return code;

        var next = root.Usings.FirstOrDefault(directive =>
            directive.Alias is not null
            || (!IsSystem(directive.Name!.ToString()) && string.CompareOrdinal(directive.Name.ToString(), name) > 0)
        );
        if (next is not null)
            return code.Insert(next.SpanStart, $"using {name};\n");

        return root.Usings.LastOrDefault() is { } last
            ? code.Insert(last.Span.End, $"\nusing {name};")
            : $"using {name};\n\n{code}";
    }

    /// <summary>Adds a constant after the last one.</summary>
    public static string AddConstant(string code, string type, string member) =>
        Add(code, type, member, one => one is FieldDeclarationSyntax field && Has(field, SyntaxKind.ConstKeyword));

    /// <summary>Adds a property after the last one.</summary>
    public static string AddProperty(string code, string type, string member) =>
        Add(code, type, member, one => one is PropertyDeclarationSyntax, one => one is ConstructorDeclarationSyntax);

    /// <summary>Adds a public method after the last one of its kind, before anything less visible.</summary>
    public static string AddMethod(string code, string type, string member) =>
        Add(
            code,
            type,
            member,
            one =>
                one is MethodDeclarationSyntax method
                && (Has(method, SyntaxKind.PublicKeyword) || method.Parent is InterfaceDeclarationSyntax),
            one => one is PropertyDeclarationSyntax or FieldDeclarationSyntax or ConstructorDeclarationSyntax
        );

    /// <summary>Adds an element to the collection expression a property starts with.</summary>
    public static string AddElement(string code, string property, string element)
    {
        var list =
            Parse(code)
                .DescendantNodes()
                .OfType<PropertyDeclarationSyntax>()
                .FirstOrDefault(one => string.Equals(one.Identifier.Text, property, StringComparison.Ordinal))
                ?.Initializer?.Value as CollectionExpressionSyntax
            ?? throw new InvalidOperationException($"The list '{property}' was not found.");
        return code.Insert(
            list.CloseBracketToken.SpanStart,
            list.Elements.Count == 0 || list.Elements.SeparatorCount == list.Elements.Count ? element : $", {element}"
        );
    }

    public static TypeDeclarationSyntax? Type(string code, string name) =>
        Parse(code)
            .DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(type => string.Equals(type.Identifier.Text, name, StringComparison.Ordinal));

    /// <summary>The parameters of a record or of a primary constructor.</summary>
    public static IReadOnlyList<(string Type, string Name)> Parameters(TypeDeclarationSyntax type) =>
        [.. (type.ParameterList?.Parameters ?? default).Select(one => (one.Type!.ToString(), one.Identifier.Text))];

    public static bool HasMember(string code, string type, string member) =>
        Type(code, type)
            ?.Members.Any(one =>
                one switch
                {
                    PropertyDeclarationSyntax property => property.Identifier.Text,
                    MethodDeclarationSyntax method => method.Identifier.Text,
                    _ => null,
                }
                    is { } name
                && string.Equals(name, member, StringComparison.Ordinal)
            )
        ?? false;

    public static string NamespaceOf(string code) =>
        Parse(code).DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().First().Name.ToString();

    private static string Add(
        string code,
        string type,
        string member,
        params Func<MemberDeclarationSyntax, bool>[] after
    )
    {
        var declaration = Type(code, type) ?? throw new InvalidOperationException($"The type {type} was not found.");

        // A type with no members yet may end in a semicolon instead of a body.
        if (declaration.OpenBraceToken.IsKind(SyntaxKind.None))
        {
            TextSpan end = declaration.SemicolonToken.Span;
            return code[..end.Start] + $"\n{{\n    {member}\n}}" + code[end.End..];
        }

        var previous = after
            .Select(kind => declaration.Members.LastOrDefault(kind))
            .FirstOrDefault(found => found is not null);
        return previous is null
            ? code.Insert(declaration.OpenBraceToken.Span.End, $"\n    {member}\n")
            : code.Insert(previous.Span.End, $"\n\n    {member}");
    }

    private static bool Has(MemberDeclarationSyntax member, SyntaxKind modifier) =>
        member.Modifiers.Any(one => one.IsKind(modifier));

    private static bool IsInside(string @namespace, string name) =>
        string.Equals(@namespace, name, StringComparison.Ordinal)
        || @namespace.StartsWith(name + ".", StringComparison.Ordinal);

    private static bool IsSystem(string name) => name.Split('.')[0] is "System";

    private static CompilationUnitSyntax Parse(string code) =>
        CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Preview)).GetCompilationUnitRoot();
}
