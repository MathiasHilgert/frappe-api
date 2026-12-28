using System.Reflection;
using System.Text.RegularExpressions;

namespace Frappe.ArchitectureTests;

/// <summary>Between a trigger and its handler there is nothing, and only a trigger runs the pipeline.</summary>
public sealed partial class HandlerTests
{
    private const string Pipeline = "Frappe.Platform.Triggers.ITriggerPipeline";
    private const string CacheKeys = "Frappe.Platform.Application.Abstractions.Caching.CacheKeys";

    /// <summary>Endpoints and operator commands; subscribers and sagas, which are consumers alike; and jobs.</summary>
    private static readonly string[] Triggers =
    [
        "Frappe.Hosting.Defaults",
        "Frappe.Platform.Messaging.Nats",
        "Frappe.Platform.Scheduling",
    ];

    [Test]
    public async Task OnlyTheTriggers_RunThePipeline()
    {
        var runners = FrappeAssemblies
            .All.Where(assembly => References.Members(assembly, Pipeline).Contains("RunAsync", StringComparer.Ordinal))
            .Select(assembly => assembly.GetName().Name!);

        await Assert.That(runners.ToArray()).IsEquivalentTo(Triggers);
    }

    /// <summary>A use case that named one could be given it by a request, and would read what another tenant keeps.</summary>
    [Test]
    public async Task NoUseCase_NamesTheTenantOfACachedValue()
    {
        var named = PlatformAssemblies
            .ModuleApplication.Concat(PlatformAssemblies.ModulePresentation)
            .Where(assembly => References.Members(assembly, CacheKeys).Contains("InTenant", StringComparer.Ordinal))
            .Select(assembly => assembly.GetName().Name!);

        var owner = References.Members(typeof(Businesses.Infrastructure.BusinessesModule).Assembly, CacheKeys);

        await Assert.That(named.ToArray()).IsEmpty();
        await Assert.That(owner).Contains("InTenant");
    }

    [Test]
    public async Task EveryCommandAndQuery_HasExactlyOneHandler()
    {
        var types = PlatformAssemblies.ModuleApplication.SelectMany(assembly => assembly.GetTypes()).ToList();
        var handled = types
            .SelectMany(Handlers.ContractsOf)
            .CountBy(contract => contract.GetGenericArguments()[0])
            .ToDictionary();

        var wrong = types
            .Where(Handlers.IsCommandOrQuery)
            .Select(message => (message.Name, Count: handled.GetValueOrDefault(message)))
            .Where(found => found.Count != 1)
            .Select(found => $"{found.Name}: {found.Count} handlers");

        await Assert.That(handled).IsNotEmpty();
        await Assert.That(wrong.ToArray()).IsEmpty();
    }

    [Test]
    public async Task NoHandler_DecoratesAnother()
    {
        // A decorator takes the interface it implements, or is generic over every message. A handler may call the
        // handler of another message: that call joins the unit of work the trigger opened.
        var wrapping = FrappeAssemblies
            .All.SelectMany(assembly => assembly.GetTypes())
            .Where(type => Handlers.ContractsOf(type).Any())
            .Where(type =>
                type.IsGenericTypeDefinition
                || type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .SelectMany(constructor => constructor.GetParameters())
                    .Any(parameter =>
                        parameter.ParameterType.IsAssignableFrom(type) && Handlers.IsContract(parameter.ParameterType)
                    )
            );

        await Assert.That(wrapping.Select(type => type.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryErrorCode_IsDeclaredInOnePlace()
    {
        Dictionary<string, HashSet<string>> declared = new(StringComparer.Ordinal);
        string[] roots = [Path.Combine(Source.Root, "src"), .. PlatformAssemblies.ModuleNames.Select(Source.Module)];
        foreach (var file in roots.Distinct(StringComparer.Ordinal).SelectMany(root => Source.Files(root)))
        {
            if (Path.GetRelativePath(Source.Root, file).Contains("Tests", StringComparison.Ordinal))
                continue;

            foreach (Match match in DeclaredCode().Matches(await File.ReadAllTextAsync(file)))
            {
                var code = match.Groups["code"].Value;
                if (!declared.TryGetValue(code, out var files))
                    declared[code] = files = new(StringComparer.Ordinal);

                files.Add(Path.GetRelativePath(Source.Root, file));
            }
        }

        var repeated = declared
            .Where(code => code.Value.Count > 1)
            .Select(code => $"{code.Key}: {string.Join(", ", code.Value)}");

        await Assert.That(declared.Count).IsGreaterThan(20);
        await Assert.That(repeated.ToArray()).IsEmpty();
    }

    [GeneratedRegex(
        """(Error\.[A-Z][A-Za-z]+\(\s*|const string [A-Za-z]*Code\s*=\s*)"(?<code>[a-z][a-z0-9_]*(\.[a-z0-9_]+)+)"\s*[,;]""",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex DeclaredCode();
}
