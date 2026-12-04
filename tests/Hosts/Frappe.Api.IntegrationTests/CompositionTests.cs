using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Api.IntegrationTests;

/// <summary>
/// How the Api host composes its modules (S3, S5, S6). The MOD-07 and MOD-10 checks are pure functions over a list of entries, run on the
/// host's real list and on sample entries that break each rule, so each check is proven able to fail.
/// </summary>
public sealed class CompositionTests
{
    /// <summary>Service types the framework resolves as a sequence: several registrations of one of them are expected, never a conflict.</summary>
    private static readonly Type[] SequenceServices =
    [
        typeof(IHostedService), typeof(IConfigureOptions<>), typeof(IPostConfigureOptions<>), typeof(IValidateOptions<>),
        typeof(IOptionsChangeTokenSource<>),
    ];

    [Test]
    public async Task The_host_starts_with_its_real_composition()
    {
        // Arrange
        var run = $"composition-{Guid.NewGuid():N}";
        using var built = new HostBuiltWatch(run);
        string[] args = ["--environment", Environments.Production, "--urls", "http://127.0.0.1:0", "--frappe-test-run", run];

        // Act
        var program = Task.Run(() => typeof(ApiComposition).Assembly.EntryPoint!.Invoke(null, [args]) as Task ?? Task.CompletedTask);
        await Task.WhenAny(built.Host, program).WaitAsync(TimeSpan.FromSeconds(30));
        if (program.IsCompleted)
        {
            await program;
        }

        var host = await built.Host;
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var onStarted = lifetime.ApplicationStarted.Register(() => signal.TrySetResult());
        var started = await Task.WhenAny(signal.Task, program).WaitAsync(TimeSpan.FromSeconds(30));
        lifetime.StopApplication();
        await program.WaitAsync(TimeSpan.FromSeconds(30));

        // Assert
        await Assert.That(started).IsNotEqualTo(program);
    }

    [Test]
    public async Task A_wrong_registration_fails_the_build_in_production()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.AddFrappeApi();
        builder.Services.AddSingleton<NeedsAMissingService>();

        // Act
        var failure = Assert.Throws<AggregateException>(() => builder.Build());

        // Assert
        await Assert.That(failure.Message).Contains(nameof(NeedsAMissingService));
    }

    [Test]
    public async Task Adding_the_entries_runs_every_add_once()
    {
        // Arrange
        var ran = new List<string>();
        ModuleEntry[] entries = [new(Recording(ran, "first"), null), new(Recording(ran, "second"), null)];
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        // Act
        entries.AddTo(builder);

        // Assert
        await Assert.That(ran).IsEquivalentTo(["first", "second"]);
    }

    [Test]
    public async Task Mapping_the_entries_gives_every_map_the_original_routes()
    {
        // Arrange
        await using var app = WebApplication.CreateBuilder().Build();
        var received = new List<IEndpointRouteBuilder>();
        ModuleEntry[] entries =
        [
            new(Samples.AddNothing, routes => { received.Add(routes); return new OtherRoutes(); }),
            new(Samples.AddNothing, null),
            new(Samples.AddNothing, routes => { received.Add(routes); return routes; }),
        ];

        // Act
        entries.MapTo(app);

        // Assert
        await Assert.That(received).Count().IsEqualTo(2);
        await Assert.That(received.All(routes => ReferenceEquals(routes, app))).IsTrue();
    }

    [Test]
    public async Task Every_module_directory_is_named_once_by_the_host()
    {
        // Arrange
        var directories = ModuleDirectories();

        // Act
        var failures = ModuleNamingFailures(ApiModules.All, directories).Concat(ModuleHomeFailures(ApiModules.All));

        // Assert
        await Assert.That(failures).IsEmpty();
    }

    [Test]
    public async Task Module_home_check_fails_on_an_add_outside_an_infrastructure_assembly()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddNothing, null)];

        // Act
        var failures = ModuleHomeFailures(entries);

        // Assert
        await Assert.That(failures).IsEquivalentTo([$"MOD-07: {nameof(Samples)}.{nameof(Samples.AddNothing)} is declared in "
            + $"'Frappe.{Samples.Module}', not in a 'Frappe.<M>.Infrastructure' assembly."]);
    }

    [Test]
    public async Task Module_naming_check_fails_on_a_duplicate_entry()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddNothing, null), new(Samples.AddNothing, null)];

        // Act
        var failures = ModuleNamingFailures(entries, [Samples.Module]);

        // Assert
        await Assert.That(failures).IsEquivalentTo([$"MOD-07: module '{Samples.Module}' is named 2 times in the host's list."]);
    }

    [Test]
    public async Task Module_naming_check_fails_on_a_directory_nobody_names()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddNothing, null)];

        // Act
        var failures = ModuleNamingFailures(entries, [Samples.Module, "Orders"]);

        // Assert
        await Assert.That(failures).IsEquivalentTo(["MOD-07: module 'Orders' is named 0 times in the host's list."]);
    }

    [Test]
    public async Task Module_naming_check_fails_on_a_map_from_another_module()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddNothing, Samples.MapNothing)];

        // Act
        var failures = ModuleNamingFailures(entries, [Samples.Module]);

        // Assert
        await Assert.That(failures).IsEquivalentTo([$"MOD-07: {nameof(Samples)}.{nameof(Samples.AddNothing)} is paired with a Map from "
            + $"'Frappe.{Samples.Module}', not from 'Frappe.{Samples.Module}.Api'."]);
    }

    [Test]
    public async Task Order_check_fails_when_two_entries_register_one_single_service_with_equal_instances()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddClockInstanceA, null), new(Samples.AddClockInstanceB, null)];

        // Act
        var failures = OrderFailures(entries);

        // Assert
        await Assert.That(failures).Contains(failure => failure.StartsWith("MOD-10:", StringComparison.Ordinal)
            && failure.Contains(nameof(Samples.AddClockInstanceA), StringComparison.Ordinal)
            && failure.Contains(nameof(Samples.AddClockInstanceB), StringComparison.Ordinal));
    }

    [Test]
    public async Task Every_module_registers_the_same_in_any_order()
    {
        // Arrange
        var entries = ApiModules.All;

        // Act
        var failures = OrderFailures(entries);

        // Assert
        await Assert.That(failures).IsEmpty();
    }

    [Test]
    public async Task Order_check_fails_when_two_entries_register_one_single_service()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddClockA, null), new(Samples.AddClockB, null)];

        // Act
        var failures = OrderFailures(entries);

        // Assert
        await Assert.That(failures).Contains(failure => failure.StartsWith("MOD-10:", StringComparison.Ordinal)
            && failure.Contains(nameof(ISampleClock), StringComparison.Ordinal)
            && failure.Contains(nameof(Samples.AddClockA), StringComparison.Ordinal)
            && failure.Contains(nameof(Samples.AddClockB), StringComparison.Ordinal));
    }

    [Test]
    public async Task Order_check_fails_when_an_entry_depends_on_a_previous_one()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddClockA, null), new(Samples.AddClockUnlessPresent, null)];

        // Act
        var failures = OrderFailures(entries);

        // Assert
        await Assert.That(failures).Contains(failure => failure.StartsWith("MOD-10:", StringComparison.Ordinal)
            && failure.Contains(nameof(Samples.AddClockUnlessPresent), StringComparison.Ordinal)
            && failure.Contains("after the others", StringComparison.Ordinal));
    }

    [Test]
    public async Task Order_check_accepts_sequence_services_from_two_entries()
    {
        // Arrange
        ModuleEntry[] entries = [new(Samples.AddWorkerA, null), new(Samples.AddWorkerB, null)];

        // Act
        var failures = OrderFailures(entries);

        // Assert
        await Assert.That(failures).IsEmpty();
    }

    /// <summary>
    /// MOD-07 (S3): every directory under <c>src/Modules</c> is named exactly once; the module of an entry is the
    /// <c>&lt;M&gt;</c> of the assembly <c>Frappe.&lt;M&gt;.Infrastructure</c> that declares its Add.
    /// </summary>
    private static List<string> ModuleNamingFailures(IReadOnlyList<ModuleEntry> entries, IReadOnlyList<string> directories)
    {
        var named = entries.Select(ModuleName).ToList();
        List<string> failures = [.. directories.Union(named, StringComparer.Ordinal)
            .Select(module => (Module: module, Count: named.Count(name => name == module), Exists: directories.Contains(module)))
            .Where(module => module.Count != 1 || !module.Exists)
            .Select(module => module.Exists
                ? $"MOD-07: module '{module.Module}' is named {module.Count} times in the host's list."
                : $"MOD-07: the host's list names '{module.Module}', which is no directory under src/Modules.")];
        failures.AddRange(entries
            .Where(entry => entry.Map is not null && MapAssembly(entry) != $"Frappe.{ModuleName(entry)}.Api")
            .Select(entry => $"MOD-07: {Name(entry)} is paired with a Map from '{MapAssembly(entry)}', "
                + $"not from 'Frappe.{ModuleName(entry)}.Api'."));
        return failures;
    }

    /// <summary>MOD-07 (S3): the Add of every entry is declared in an assembly <c>Frappe.&lt;M&gt;.Infrastructure</c>.</summary>
    private static List<string> ModuleHomeFailures(IReadOnlyList<ModuleEntry> entries) =>
        [.. entries.Where(entry => !IsInfrastructure(AddAssembly(entry)))
            .Select(entry => $"MOD-07: {Name(entry)} is declared in '{AddAssembly(entry)}', not in a 'Frappe.<M>.Infrastructure' assembly.")];

    private static string AddAssembly(ModuleEntry entry) => entry.Add.Method.DeclaringType!.Assembly.GetName().Name!;

    private static bool IsInfrastructure(string assembly) =>
        assembly.Length > "Frappe..Infrastructure".Length
        && assembly.StartsWith("Frappe.", StringComparison.Ordinal) && assembly.EndsWith(".Infrastructure", StringComparison.Ordinal);

    private static string MapAssembly(ModuleEntry entry) => entry.Map!.Method.DeclaringType!.Assembly.GetName().Name!;

    /// <summary>
    /// MOD-10 (S5): what an entry's Add registers alone equals what it registers after all the others (a registration the others already
    /// made identically counts as made), and no service type resolved as a single service ends up with two registrations from the entries.
    /// </summary>
    private static List<string> OrderFailures(IReadOnlyList<ModuleEntry> entries)
    {
        var alone = entries.Select(entry => Registrations(entry, [])).ToList();
        var failures = new List<string>();
        for (var index = 0; index < entries.Count; index++)
        {
            var others = entries.Where((_, other) => other != index).ToList();
            var after = Registrations(entries[index], others);
            var madeByOthers = others.SelectMany(other => Registrations(other, [])).ToHashSet();
            var aloneCounts = alone[index].CountBy(registration => registration).ToDictionary();
            var afterCounts = after.CountBy(registration => registration).ToDictionary();
            var differing = aloneCounts.Keys.Union(afterCounts.Keys).Where(registration =>
            {
                var missingCount = aloneCounts.GetValueOrDefault(registration) - afterCounts.GetValueOrDefault(registration);
                return missingCount < 0 || (missingCount > 0 && !madeByOthers.Contains(registration));
            });
            failures.AddRange(differing.Select(registration =>
                $"MOD-10: {Name(entries[index])} registers {registration} differently alone and after the others."));
        }

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        var owners = new List<(ModuleEntry Entry, ServiceDescriptor Descriptor)>();
        foreach (var entry in entries)
        {
            var start = builder.Services.Count;
            entry.Add(builder);
            owners.AddRange(builder.Services.Skip(start).Select(descriptor => (entry, descriptor)));
        }

        var single = owners.Where(owned => builder.Services.Contains(owned.Descriptor) && !IsSequence(owned.Descriptor.ServiceType))
            .GroupBy(owned => (owned.Descriptor.ServiceType, owned.Descriptor.ServiceKey))
            .Where(group => group.Count() > 1);
        failures.AddRange(single.Select(group =>
            $"MOD-10: {group.Key.ServiceType} is resolved as a single service and registered by "
            + $"{string.Join(", ", group.Select(owned => Name(owned.Entry)).Distinct())}."));
        return failures;
    }

    /// <summary>What <paramref name="entry"/>'s Add registers on an empty host after <paramref name="before"/> ran.</summary>
    private static List<Registration> Registrations(ModuleEntry entry, IReadOnlyList<ModuleEntry> before)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        foreach (var other in before)
        {
            other.Add(builder);
        }

        var start = builder.Services.Count;
        entry.Add(builder);
        return [.. builder.Services.Skip(start).Select(Registration.Of)];
    }

    private static Func<IHostApplicationBuilder, IHostApplicationBuilder> Recording(List<string> ran, string name) => builder =>
    {
        ran.Add(name);
        return builder;
    };

    private static bool IsSequence(Type serviceType) =>
        SequenceServices.Contains(serviceType.IsGenericType ? serviceType.GetGenericTypeDefinition() : serviceType);

    /// <summary>
    /// The module of <paramref name="entry"/>: <c>&lt;M&gt;</c> of the assembly <c>Frappe.&lt;M&gt;.Infrastructure</c> that declares its Add;
    /// an Add declared anywhere else names its assembly without <c>Frappe.</c>, and <see cref="ModuleHomeFailures"/> reports it.
    /// </summary>
    private static string ModuleName(ModuleEntry entry)
    {
        var assembly = AddAssembly(entry);
        if (IsInfrastructure(assembly))
        {
            return assembly["Frappe.".Length..^".Infrastructure".Length];
        }

        return assembly.StartsWith("Frappe.", StringComparison.Ordinal) ? assembly["Frappe.".Length..] : assembly;
    }

    private static string Name(ModuleEntry entry) => $"{entry.Add.Method.DeclaringType!.Name}.{entry.Add.Method.Name}";

    /// <summary>The directories under <c>src/Modules</c>; none when it does not exist yet.</summary>
    private static List<string> ModuleDirectories()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Frappe.slnx")))
        {
            root = root.Parent ?? throw new InvalidOperationException("No Frappe.slnx above the test binaries.");
        }

        var modules = new DirectoryInfo(Path.Combine(root.FullName, "src", "Modules"));
        return modules.Exists ? [.. modules.GetDirectories().Select(directory => directory.Name)] : [];
    }

    /// <summary>One registration, compared by what it provides and how.</summary>
    private sealed record Registration(Type ServiceType, object? Key, ServiceLifetime Lifetime, string Implementation)
    {
        public static Registration Of(ServiceDescriptor descriptor)
        {
            var keyed = descriptor.IsKeyedService;
            var implementation = (keyed ? descriptor.KeyedImplementationType : descriptor.ImplementationType)?.FullName
                ?? (keyed ? descriptor.KeyedImplementationInstance : descriptor.ImplementationInstance)?.GetType().FullName
                ?? (keyed ? descriptor.KeyedImplementationFactory?.Method : descriptor.ImplementationFactory?.Method)?.ToString()
                ?? string.Empty;
            return new Registration(descriptor.ServiceType, descriptor.ServiceKey, descriptor.Lifetime, implementation);
        }

        public override string ToString() => $"{ServiceType} ({Lifetime}) as {Implementation}";
    }

    /// <summary>
    /// Catches the host the real entry point builds, as the framework announces it, by the run id it was given on its command line; other
    /// tests' hosts are ignored.
    /// </summary>
    private sealed class HostBuiltWatch : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly string _run;
        private readonly TaskCompletionSource<IHost> _host = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly List<IDisposable> _subscriptions = [];
        private readonly IDisposable _all;

        public HostBuiltWatch(string run)
        {
            _run = run;
            _all = DiagnosticListener.AllListeners.Subscribe(this);
        }

        public Task<IHost> Host => _host.Task;

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == "Microsoft.Extensions.Hosting")
            {
                lock (_subscriptions)
                {
                    _subscriptions.Add(value.Subscribe(this));
                }
            }
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value is { Key: "HostBuilt", Value: IHost built }
                && built.Services.GetRequiredService<IConfiguration>()["frappe-test-run"] == _run)
            {
                _host.TrySetResult(built);
            }
        }

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void Dispose()
        {
            _all.Dispose();
            lock (_subscriptions)
            {
                _subscriptions.ForEach(subscription => subscription.Dispose());
            }
        }
    }

    private sealed class NeedsAMissingService(ISampleClock clock)
    {
        public ISampleClock Clock { get; } = clock;
    }

    /// <summary>Sample entries that each break, or keep, one rule.</summary>
    private static class Samples
    {
        public static readonly string Module = typeof(Samples).Assembly.GetName().Name!["Frappe.".Length..];

        public static IHostApplicationBuilder AddNothing(IHostApplicationBuilder builder) => builder;

        public static IHostApplicationBuilder AddClockA(IHostApplicationBuilder builder)
        {
            builder.Services.AddSingleton<ISampleClock, ClockA>();
            return builder;
        }

        public static IHostApplicationBuilder AddClockB(IHostApplicationBuilder builder)
        {
            builder.Services.AddSingleton<ISampleClock, ClockB>();
            return builder;
        }

        public static IEndpointRouteBuilder MapNothing(IEndpointRouteBuilder routes) => routes;

        public static IHostApplicationBuilder AddClockInstanceA(IHostApplicationBuilder builder)
        {
            builder.Services.AddSingleton<ISampleClock>(new ClockA());
            return builder;
        }

        public static IHostApplicationBuilder AddClockInstanceB(IHostApplicationBuilder builder)
        {
            builder.Services.Add(ServiceDescriptor.Singleton<ISampleClock>(new ClockA()));
            return builder;
        }

        public static IHostApplicationBuilder AddClockUnlessPresent(IHostApplicationBuilder builder)
        {
            builder.Services.TryAddSingleton<ISampleClock, ClockB>();
            return builder;
        }

        public static IHostApplicationBuilder AddWorkerA(IHostApplicationBuilder builder)
        {
            builder.Services.AddHostedService<WorkerA>();
            return builder;
        }

        public static IHostApplicationBuilder AddWorkerB(IHostApplicationBuilder builder)
        {
            builder.Services.AddHostedService<WorkerB>();
            return builder;
        }
    }

    /// <summary>A route builder other than the application, returned by a Map so the next one could wrongly receive it.</summary>
    private sealed class OtherRoutes : IEndpointRouteBuilder
    {
        public IServiceProvider ServiceProvider => throw new NotSupportedException();

        public ICollection<EndpointDataSource> DataSources { get; } = [];

        public IApplicationBuilder CreateApplicationBuilder() => throw new NotSupportedException();
    }

    /// <summary>A service only the sample entries register.</summary>
    private interface ISampleClock;

    private sealed class ClockA : ISampleClock;

    private sealed class ClockB : ISampleClock;

    private sealed class WorkerA : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
    }

    private sealed class WorkerB : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
    }
}
