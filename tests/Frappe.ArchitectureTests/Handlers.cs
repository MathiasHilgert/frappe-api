using Frappe.Platform.Application.Abstractions;

namespace Frappe.ArchitectureTests;

internal static class Handlers
{
    private static readonly Type[] Contracts = [typeof(ICommandHandler<,>), typeof(IQueryHandler<,>)];

    public static bool IsCommandOrQuery(Type type) =>
        type is { IsInterface: false, IsAbstract: false }
        && type.GetInterfaces()
            .Any(contract =>
                contract.IsGenericType
                && (
                    contract.GetGenericTypeDefinition() == typeof(ICommand<>)
                    || contract.GetGenericTypeDefinition() == typeof(IQuery<>)
                )
            );

    public static bool IsContract(Type type) =>
        type.IsGenericType && Contracts.Contains(type.GetGenericTypeDefinition());

    /// <summary>The handler interfaces a class implements.</summary>
    public static IEnumerable<Type> ContractsOf(Type type) =>
        type is { IsClass: true, IsAbstract: false } ? type.GetInterfaces().Where(IsContract) : [];
}
