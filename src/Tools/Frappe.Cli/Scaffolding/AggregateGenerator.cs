namespace Frappe.Cli.Scaffolding;

/// <summary>
/// Creates an aggregate with the command that brings the first one into being: the domain, its port and adapter, a
/// fake, a builder and the test that no tenant sees another's.
/// </summary>
internal static class AggregateGenerator
{
    public static void Generate(Workspace files, UseCase first)
    {
        TypedId(files, first.Aggregate.Module, first.Aggregate.Plural, first.Aggregate.Id);
        Root(files, first);
        AuditTextFiles.AddResource(files, first.Aggregate.Module, first.Aggregate.Name);
        ErrorTextFiles.AddAggregate(files, first.Aggregate);
        Name(files, first);
        Errors(files, first);
        Event(files, first);
        Port(files, first.Aggregate);
        Repository(files, first.Aggregate);
        Configuration(files, first.Aggregate);
        Set(files, first.Aggregate);
        Builder(files, first);
        Fake(files, first);
        NameTests(files, first);
        Seed(files, first);
        IsolationTests(files, first);
    }

    /// <summary>The typed id of an aggregate, or of something another module owns.</summary>
    public static void TypedId(Workspace files, ModuleFolder module, string plural, string id)
    {
        files.Create(
            Path.Combine(module.Domain, plural, id + ".cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.Domain.{plural}",
                ["System.Diagnostics.CodeAnalysis", Namespaces.Domain],
                $$"""
                internal readonly record struct {{id}}(Guid Value) : IValueObject<Guid>, IParsable<{{id}}>
                {
                    public static {{id}} New() => new(Guid.CreateVersion7());

                    public static {{id}} Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

                    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out {{id}} result)
                    {
                        var parsed = Guid.TryParse(s, provider, out var value);
                        result = new {{id}}(value);
                        return parsed;
                    }
                }
                """
            )
        );
    }

    private static void Root(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var name = aggregate.Name;
        var domain = aggregate.Namespace("Domain");
        files.Create(
            aggregate.File,
            CodeFile.Write(
                domain,
                [Namespaces.Domain, Namespaces.Primitives, $"{domain}.Events"],
                $$"""
                [AuditReadBy("{{aggregate.Contract}}.view")]
                internal sealed class {{name}} : AggregateRoot<{{aggregate.Id}}>
                {
                    private {{name}}({{aggregate.Id}} id, {{name}}Name name)
                        : base(id)
                    {
                        Name = name;
                    }

                    public {{name}}Name Name { get; private set; }

                    public static Result<{{name}}> {{first.Verb}}({{name}}Name name, DateTimeOffset now)
                    {
                        var {{aggregate.One}} = new {{name}}({{aggregate.Id}}.New(), name);
                        {{aggregate.One}}.Raise(new {{first.Event}}({{aggregate.One}}.Id, name, now));
                        return {{aggregate.One}};
                    }
                }
                """
            )
        );
    }

    private static void Name(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var domain = aggregate.Namespace("Domain");
        var folder = Path.Combine(module.Domain, aggregate.Plural);
        files.Create(
            Path.Combine(folder, name + "Name.cs"),
            CodeFile.Write(
                domain,
                [Namespaces.Domain, Namespaces.Primitives],
                $$"""
                internal sealed record {{name}}Name : IValueObject<string>
                {
                    public const int MaxLength = 80;
                    public const string BlankCode = "{{aggregate.Contract}}_name.blank";
                    public const string TooLongCode = "{{aggregate.Contract}}_name.too_long";

                    private {{name}}Name(string value) => Value = value;

                    public string Value { get; }

                    public static Result<{{name}}Name> Create(string? value)
                    {
                        if (string.IsNullOrWhiteSpace(value))
                            return Error.Validation(BlankCode, "A name cannot be blank.");

                        var trimmed = value.Trim();
                        return WrittenText.LengthOf(trimmed) <= MaxLength
                            ? new {{name}}Name(trimmed)
                            : Error.Validation(TooLongCode, $"A name cannot be longer than {MaxLength} characters.");
                    }

                    public static {{name}}Name FromStorage(string value) => new(value);
                }
                """
            )
        );
    }

    private static void Errors(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var domain = aggregate.Namespace("Domain");
        var folder = Path.Combine(module.Domain, aggregate.Plural);
        files.Create(
            Path.Combine(folder, aggregate.Errors + ".cs"),
            CodeFile.Write(
                domain,
                [Namespaces.Primitives],
                $$"""
                internal static class {{aggregate.Errors}}
                {
                    public const string NotFoundCode = "{{aggregate.Contract}}.not_found";

                    public static Error NotFound({{aggregate.Id}} id) =>
                        Error.NotFound(NotFoundCode, $"{{name}} {id.Value} was not found.");
                }
                """
            )
        );
    }

    private static void Event(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var domain = aggregate.Namespace("Domain");
        var folder = Path.Combine(module.Domain, aggregate.Plural);
        files.Create(
            Path.Combine(folder, "Events", first.Event + ".cs"),
            CodeFile.Write(
                $"{domain}.Events",
                [Namespaces.Domain],
                $$"""
                [Metric("{{first.EventName}}")]
                internal sealed record {{first.Event}}({{aggregate.Id}} {{aggregate.Id}}, {{name}}Name Name, DateTimeOffset {{first.Moment}})
                    : IDomainEvent;
                """
            )
        );
    }

    private static void Port(Workspace files, Aggregate aggregate)
    {
        var (name, module) = (aggregate.Name, aggregate.Module);
        var domain = aggregate.Namespace("Domain");
        var ports = $"Frappe.{module.Name}.Application.Ports";
        files.Create(
            Path.Combine(module.Application, "Ports", aggregate.Repository + ".cs"),
            CodeFile.Write(
                ports,
                [domain],
                $$"""
                internal interface {{aggregate.Repository}}
                {
                    Task<{{name}}?> GetAsync({{aggregate.Id}} id, CancellationToken cancellationToken);

                    void Add({{name}} {{aggregate.One}});
                }
                """
            )
        );
    }

    private static void Repository(Workspace files, Aggregate aggregate)
    {
        var (name, module) = (aggregate.Name, aggregate.Module);
        var context = $"{module.Name}DbContext";
        var domain = aggregate.Namespace("Domain");
        var persistence = $"Frappe.{module.Name}.Infrastructure.Persistence";
        var ports = $"Frappe.{module.Name}.Application.Ports";
        var folder = Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural);
        files.Create(
            Path.Combine(folder, name + "Repository.cs"),
            CodeFile.Write(
                $"{persistence}.{aggregate.Plural}",
                [ports, domain, Namespaces.EntityFramework],
                $$"""
                internal sealed class {{name}}Repository({{context}} context) : {{aggregate.Repository}}
                {
                    public Task<{{name}}?> GetAsync({{aggregate.Id}} id, CancellationToken cancellationToken) =>
                        context.{{aggregate.Plural}}.FirstOrDefaultAsync({{aggregate.One}} => {{aggregate.One}}.Id == id, cancellationToken);

                    public void Add({{name}} {{aggregate.One}}) => context.{{aggregate.Plural}}.Add({{aggregate.One}});
                }
                """
            )
        );
    }

    private static void Configuration(Workspace files, Aggregate aggregate)
    {
        var (name, module) = (aggregate.Name, aggregate.Module);
        var domain = aggregate.Namespace("Domain");
        var persistence = $"Frappe.{module.Name}.Infrastructure.Persistence";
        var folder = Path.Combine(module.Infrastructure, "Persistence", aggregate.Plural);
        files.Create(
            Path.Combine(folder, name + "Configuration.cs"),
            CodeFile.Write(
                $"{persistence}.{aggregate.Plural}",
                [domain, Namespaces.EntityFramework, $"{Namespaces.EntityFramework}.Metadata.Builders"],
                $$"""
                internal sealed class {{name}}Configuration : IEntityTypeConfiguration<{{name}}>
                {
                    public void Configure(EntityTypeBuilder<{{name}}> builder)
                    {
                        builder.ToTable("{{aggregate.Table}}");
                        builder.HasKey({{aggregate.One}} => {{aggregate.One}}.Id);
                        builder.Property({{aggregate.One}} => {{aggregate.One}}.Name).HasMaxLength({{name}}Name.MaxLength);
                    }
                }
                """
            )
        );
    }

    private static void Set(Workspace files, Aggregate aggregate)
    {
        var (name, module) = (aggregate.Name, aggregate.Module);
        var context = $"{module.Name}DbContext";
        var domain = aggregate.Namespace("Domain");
        files.Change(Path.Combine(module.Infrastructure, "Persistence", context + ".cs"), code =>
            CodeFile.AddUsing(
                CodeFile.AddProperty(code, context, $"public DbSet<{name}> {aggregate.Plural} => Set<{name}>();"),
                domain
            )
        );
    }

    private static void Builder(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var tests = $"Frappe.{module.Name}.UnitTests";
        var domain = aggregate.Namespace("Domain");
        files.Create(
            Path.Combine(module.UnitTests, "Builders", name + "Builder.cs"),
            CodeFile.Write(
                $"{tests}.Builders",
                [domain, Namespaces.Domain],
                $$"""
                /// <summary>Builds a valid {{Words.Sentence(
                    name
                )}}; each test states only what matters to it.</summary>
                internal sealed class {{name}}Builder
                {
                    public static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

                    private string _name = "First";

                    public static {{name}}Name Name(string value) => {{name}}Name.Create(value).Value;

                    public {{name}}Builder Named(string name)
                    {
                        _name = name;
                        return this;
                    }

                    public {{name}} Build()
                    {
                        var {{aggregate.One}} = {{name}}.{{first.Verb}}(Name(_name), Now).Value;
                        ((IAggregateRoot){{aggregate.One}}).ClearDomainEvents();
                        return {{aggregate.One}};
                    }
                }
                """
            )
        );
    }

    private static void Fake(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var tests = $"Frappe.{module.Name}.UnitTests";
        var domain = aggregate.Namespace("Domain");
        files.Create(
            Path.Combine(module.UnitTests, "Fakes", $"Fake{name}Repository.cs"),
            CodeFile.Write(
                $"{tests}.Fakes",
                [$"Frappe.{module.Name}.Application.Ports", domain],
                $$"""
                /// <summary>An in-memory repository: whatever was added is there to be found.</summary>
                internal sealed class Fake{{name}}Repository(params {{name}}[] stored) : {{aggregate.Repository}}
                {
                    private readonly List<{{name}}> _added = [];

                    public IReadOnlyList<{{name}}> Added => _added;

                    public Task<{{name}}?> GetAsync({{aggregate.Id}} id, CancellationToken cancellationToken) =>
                        Task.FromResult(stored.Concat(_added).FirstOrDefault({{aggregate.One}} => {{aggregate.One}}.Id == id));

                    public void Add({{name}} {{aggregate.One}}) => _added.Add({{aggregate.One}});
                }
                """
            )
        );
    }

    private static void NameTests(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var tests = $"Frappe.{module.Name}.UnitTests";
        var domain = aggregate.Namespace("Domain");
        files.Create(
            Path.Combine(module.UnitTests, aggregate.Plural, name + "NameTests.cs"),
            CodeFile.Write(
                $"{tests}.{aggregate.Plural}",
                [domain],
                $$"""
                public sealed class {{name}}NameTests
                {
                    [Test]
                    public async Task Name_IsTrimmed() =>
                        await Assert.That({{name}}Name.Create("  First ").Value.Value).IsEqualTo("First");

                    [Test]
                    [Arguments(null)]
                    [Arguments(" ")]
                    public async Task BlankName_IsRefused(string? value) =>
                        await Assert.That({{name}}Name.Create(value).Error.Code).IsEqualTo({{name}}Name.BlankCode);

                    [Test]
                    public async Task NameAtTheLimit_IsTaken_AndOneLonger_IsRefused()
                    {
                        var longest = new string('a', {{name}}Name.MaxLength);

                        await Assert.That({{name}}Name.Create(longest).IsSuccess).IsTrue();
                        await Assert.That({{name}}Name.Create(longest + "a").Error.Code).IsEqualTo({{name}}Name.TooLongCode);
                    }
                }
                """
            )
        );
    }

    private static void Seed(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var tests = $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}";
        var folder = Path.Combine(module.IntegrationTests, aggregate.Plural);
        files.Create(
            Path.Combine(folder, name + "Seed.cs"),
            CodeFile.Write(
                tests,
                [
                    first.Namespace("Application"),
                    aggregate.Namespace("Domain"),
                    Namespaces.Tenancy,
                    Namespaces.Primitives,
                    "Frappe.Platform.Triggers",
                ],
                $$"""
                /// <summary>Creates what other tests start from, through the real pipeline.</summary>
                internal static class {{name}}Seed
                {
                    public static async Task<{{aggregate.Id}}> New{{name}}Async(
                        this {{module.Name}}App app,
                        TenantId tenant,
                        string name = "First"
                    )
                    {
                        var outcome = await app.ClientFor(tenant, "{{first.Permission}}")
                            .SendAsync<{{first.Name}}, Result<{{aggregate.Id}}>>(new({{name}}Name.Create(name).Value));
                        return outcome.Status == TriggerStatus.Succeeded
                            ? outcome.Value!.Value
                            : throw new InvalidOperationException($"{{first.Name}} ended as {outcome.Status}.");
                    }
                }
                """
            )
        );
    }

    private static void IsolationTests(Workspace files, UseCase first)
    {
        var aggregate = first.Aggregate;
        var (name, module) = (aggregate.Name, aggregate.Module);
        var tests = $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}";
        var folder = Path.Combine(module.IntegrationTests, aggregate.Plural);
        files.Create(
            Path.Combine(folder, name + "IsolationTests.cs"),
            CodeFile.Write(
                tests,
                [],
                $$"""
                [ClassDataSource<{{module.Name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class {{name}}IsolationTests({{module.Name}}App app)
                {
                    private const string Count = "SELECT count(*) FROM {{module.Schema}}.{{aggregate.Table}}";

                    [Test]
                    public async Task {{name}}_OfOneTenant_IsInvisibleToAnother_AndToNone()
                    {
                        var tenant = await app.NewTenantAsync();
                        var other = await app.NewTenantAsync();
                        await app.New{{name}}Async(tenant);

                        await Assert.That(await app.ScalarAsRuntimeAsync<long>(tenant, Count)).IsEqualTo(1);
                        await Assert.That(await app.ScalarAsRuntimeAsync<long>(other, Count)).IsEqualTo(0);
                        await Assert.That(await app.ScalarAsRuntimeAsync<long>(tenant: null, Count)).IsEqualTo(0);
                    }
                }
                """
            )
        );
    }
}
