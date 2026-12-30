using System.Reflection;
using Frappe.Hosting.Defaults;
using Microsoft.Extensions.Options;

namespace Frappe.ArchitectureTests;

/// <summary>Rules over the hosts and over what configures them.</summary>
public sealed class HostTests
{
    private static readonly Assembly Defaults = typeof(HostRole).Assembly;

    private static readonly IReadOnlyList<Assembly> Hosts =
    [
        System.Reflection.Assembly.Load("Frappe.Api"),
        System.Reflection.Assembly.Load("Frappe.Worker"),
        System.Reflection.Assembly.Load("Frappe.Jobs"),
        System.Reflection.Assembly.Load("Frappe.Migrator"),
        Defaults,
    ];

    /// <summary>Every Frappe assembly a host loads: whatever binds configuration is among them.</summary>
    private static readonly IReadOnlyList<Assembly> Configured = Closure(Hosts);

    [Test]
    public async Task HostCode_NeverReferencesAModule()
    {
        // Only Frappe.Hosting.Modules knows the modules; a host that used a Presentation or Infrastructure type
        // would be coupled to one of them.
        var coupled = Hosts.SelectMany(host =>
            host.GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name =>
                    name.StartsWith("Frappe.", StringComparison.Ordinal)
                    && !name.StartsWith("Frappe.Platform.", StringComparison.Ordinal)
                    && !name.StartsWith("Frappe.Hosting.", StringComparison.Ordinal)
                )
                .Select(name => $"{host.GetName().Name} -> {name}")
        );

        await Assert.That(coupled.ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryHost_IsComposedFromTheSharedDefaultsAndTheModuleList()
    {
        var incomplete = Hosts
            .Where(host => host != Defaults)
            .Where(host =>
            {
                var references = host.GetReferencedAssemblies()
                    .Select(reference => reference.Name)
                    .ToHashSet(StringComparer.Ordinal);
                return !references.Contains("Frappe.Hosting.Defaults")
                    || !references.Contains("Frappe.Hosting.Modules");
            });

        await Assert.That(incomplete.Select(host => host.GetName().Name).ToArray()).IsEmpty();
    }

    /// <summary>One that did not would start next to the one that works, whatever it was asked for.</summary>
    [Test]
    public async Task EveryHost_AnswersWhatItIsStartedWith()
    {
        var silent = Hosts
            .Where(host => host != Defaults)
            .Where(host =>
                !References
                    .Members(host, typeof(HostArguments).FullName!)
                    .Contains(nameof(HostArguments.AnswerAsync), StringComparer.Ordinal)
            );

        await Assert.That(silent.Select(host => host.GetName().Name).ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryOptionsClass_HasAValidator()
    {
        // An Options class is one that names its configuration section. Each has an IValidateOptions next to it,
        // so a host with missing or invalid configuration refuses to start instead of failing at first use.
        var options = Configured
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type =>
                type is { IsClass: true, IsAbstract: false }
                && type.GetField("Section", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    is { IsLiteral: true }
            )
            .ToList();
        var validated = Configured
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetInterfaces())
            .Where(contract =>
                contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IValidateOptions<>)
            )
            .Select(contract => contract.GetGenericArguments()[0])
            .ToHashSet();

        await Assert.That(options.Count).IsGreaterThanOrEqualTo(5);
        await Assert
            .That(options.Where(type => !validated.Contains(type)).Select(type => type.FullName).ToArray())
            .IsEmpty();
    }

    [Test]
    public async Task DataAnnotations_AppearOnlyOnOptionsClasses()
    {
        var annotated = Configured
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.Name.EndsWith("Options", StringComparison.Ordinal))
            .Where(type =>
                type.GetProperties(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
                    )
                    .Any(property =>
                        property
                            .GetCustomAttributes(inherit: false)
                            .Any(attribute => attribute is System.ComponentModel.DataAnnotations.ValidationAttribute)
                    )
            );

        await Assert.That(annotated.Select(type => type.FullName).ToArray()).IsEmpty();
    }

    private static List<Assembly> Closure(IEnumerable<Assembly> roots)
    {
        Dictionary<string, Assembly> seen = new(StringComparer.Ordinal);
        Queue<Assembly> pending = new(roots);
        while (pending.TryDequeue(out var assembly))
        {
            if (!seen.TryAdd(assembly.GetName().Name!, assembly))
                continue;

            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name!.StartsWith("Frappe.", StringComparison.Ordinal))
                    pending.Enqueue(System.Reflection.Assembly.Load(reference));
            }
        }

        return [.. seen.Values, .. PlatformAssemblies.ModuleInfrastructure, .. PlatformAssemblies.ModulePresentation];
    }
}
