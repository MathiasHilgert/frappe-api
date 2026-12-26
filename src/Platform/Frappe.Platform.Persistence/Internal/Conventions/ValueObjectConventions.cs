using System.Reflection;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>Maps every value object of a module, found by scanning the module's assemblies.</summary>
internal static class ValueObjectConventions
{
    public static void Apply(ModelConfigurationBuilder configuration, Assembly contextAssembly)
    {
        configuration.Properties<LocalizedText>().HaveConversion<LocalizedTextConverter>().HaveColumnType("jsonb");
        configuration.Properties<TranslatedText>().HaveConversion<TranslatedTextConverter>().HaveColumnType("jsonb");

        foreach (var type in ModuleTypes(contextAssembly))
        {
            if (ValueTypeOf(type) is not { } valueType)
                continue;

            if (type.IsDefined(typeof(PersonalAttribute), inherit: false))
            {
                // A personal value object is never stored as it is: the encryption convention maps its ciphertext.
                configuration.IgnoreAny(type);
                continue;
            }

            configuration
                .Properties(type)
                .HaveConversion(typeof(ValueObjectConverter<,>).MakeGenericType(type, valueType));
        }
    }

    public static Type? ValueTypeOf(Type type) =>
        type.GetInterfaces()
            .FirstOrDefault(contract =>
                contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IValueObject<>)
            )
            ?.GetGenericArguments()[0];

    /// <summary>The types of the context's module (the assemblies sharing its name prefix) and of the platform's domain.</summary>
    private static IEnumerable<Type> ModuleTypes(Assembly contextAssembly)
    {
        var name = contextAssembly.GetName().Name!;
        var prefix = name[..(name.AsSpan().LastIndexOf('.') + 1)];
        var assemblies = contextAssembly
            .GetReferencedAssemblies()
            .Where(reference => reference.Name!.StartsWith(prefix, StringComparison.Ordinal))
            .Select(Assembly.Load)
            .Append(contextAssembly)
            .Append(typeof(IValueObject<>).Assembly);

        return assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false });
    }
}
