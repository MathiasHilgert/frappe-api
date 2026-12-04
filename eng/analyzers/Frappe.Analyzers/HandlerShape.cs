using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Frappe.Analyzers;

/// <summary>
/// The handler ports and message markers of Frappe.UseCases, and the shape a handler has (CQRS-02): a top-level, non-generic,
/// non-file-local internal sealed class named after the one record message it handles. The generator and FRP004 share it, so a handler
/// the generator leaves out is always one FRP004 reports.
/// </summary>
internal static class HandlerShape
{
    private const string UseCases = "Frappe.UseCases";

    private static readonly ImmutableHashSet<string> Ports = ["ICommandHandler`1", "ICommandHandler`2", "IQueryHandler`2"];

    private static readonly ImmutableHashSet<string> Markers = ["ICommand", "ICommand`1", "IQuery`1"];

    private static readonly ImmutableHashSet<string> QueryMarker = ["IQuery`1"];

    /// <summary>The handler ports <paramref name="type"/> implements.</summary>
    public static ImmutableArray<INamedTypeSymbol> PortsOf(INamedTypeSymbol type) =>
        [.. type.AllInterfaces.Where(contract => IsUseCases(contract, Ports))];

    /// <summary>Whether <paramref name="type"/> is a message: a concrete type that implements a message marker.</summary>
    public static bool IsMessage(INamedTypeSymbol type) =>
        type.TypeKind is TypeKind.Class or TypeKind.Struct && !type.IsAbstract
        && type.AllInterfaces.Any(contract => IsUseCases(contract, Markers));

    /// <summary>The result type of the query marker <c>IQuery&lt;TResult&gt;</c> when <paramref name="contract"/> is one; null otherwise.</summary>
    public static ITypeSymbol? QueryResultOf(INamedTypeSymbol contract) =>
        IsUseCases(contract, QueryMarker) ? contract.TypeArguments[0] : null;

    /// <summary>The message a port handles: its first type argument.</summary>
    public static ITypeSymbol MessageOf(INamedTypeSymbol port) => port.TypeArguments[0];

    /// <summary>
    /// How <paramref name="handler"/>, which implements <paramref name="ports"/> (at least one), breaks the shape of a handler, worded
    /// to follow its name; null when it has the shape.
    /// </summary>
    public static string? FlawOf(INamedTypeSymbol handler, ImmutableArray<INamedTypeSymbol> ports)
    {
        if (ports.Length > 1)
        {
            return "implements more than one handler port";
        }

        if (DeclarationFlawOf(handler) is { } flaw)
        {
            return flaw;
        }

        var message = MessageOf(ports[0]);
        if (!message.IsRecord)
        {
            return $"handles {message.Name}, which is not a record";
        }

        return handler.Name == message.Name + "Handler" ? null : $"is not named {message.Name}Handler";
    }

    /// <summary>
    /// How the declaration of <paramref name="handler"/> is not a top-level, non-generic, non-file-local internal sealed class; null
    /// when it is one.
    /// </summary>
    private static string? DeclarationFlawOf(INamedTypeSymbol handler)
    {
        if (handler.TypeKind != TypeKind.Class || handler.IsRecord)
        {
            return "is not a class";
        }

        if (handler.ContainingType is not null)
        {
            return "is nested in another type";
        }

        if (handler.IsGenericType)
        {
            return "is generic";
        }

        if (handler.IsFileLocal)
        {
            return "is file-local";
        }

        if (handler.DeclaredAccessibility != Accessibility.Internal || !handler.IsSealed)
        {
            return "is not internal sealed";
        }

        return null;
    }

    private static bool IsUseCases(INamedTypeSymbol contract, ImmutableHashSet<string> names) =>
        names.Contains(contract.MetadataName) && contract.ContainingNamespace.ToDisplayString() == UseCases;
}
