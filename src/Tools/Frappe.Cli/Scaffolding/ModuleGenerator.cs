using System.Xml.Linq;

namespace Frappe.Cli.Scaffolding;

/// <summary>Creates a module: five projects, two test projects, and every list in the repository that names modules.</summary>
internal static class ModuleGenerator
{
    private const string Platform = @"..\..\..\Platform\";

    private static readonly string[] Layers = ["Application", "Contracts", "Domain", "Infrastructure", "Presentation"];

    private static readonly string[] Taken =
    [
        "Api",
        "Cli",
        "Common",
        "BuildingBlocks",
        "Hosting",
        "Hosts",
        "Jobs",
        "Migrator",
        "Platform",
        "Shared",
        "Utils",
        "Widgets",
        "Worker",
    ];

    public static ModuleFolder Generate(Workspace files, string name, string owner)
    {
        if (!Words.IsPascal(name) || Taken.Contains(name, StringComparer.Ordinal))
            throw new InvalidOperationException(
                $"'{name}' cannot name a module: use a free name in PascalCase, for example Orders."
            );
        if (owner is not ['@', _, ..])
            throw new InvalidOperationException(
                $"The owner is a GitHub user or team, for example @frappe/orders; '{owner}' is not."
            );

        ModuleFolder module = new(files.Root, name);
        if (Directory.Exists(module.Source) || Directory.Exists(module.Tests))
            throw new InvalidOperationException($"The module '{name}' already exists.");

        Projects(files, module);
        Code(files, module);
        AuditTextFiles.Create(files, module);
        ErrorTextFiles.Create(files, module);
        Tests(files, module);
        Register(files, module, owner);
        return module;
    }

    /// <summary>Adds a project reference after the last one, if the project does not have it yet.</summary>
    /// <returns>Whether it was added, which changes the lock files.</returns>
    public static bool AddReference(Workspace files, string project, string referenced)
    {
        var relative = Path.GetRelativePath(Path.GetDirectoryName(project)!, referenced).Replace('/', '\\');
        var text = files.Read(project);
        if (text.Contains(relative, StringComparison.Ordinal))
            return false;

        files.Change(project, code =>
        {
            var last = code.LastIndexOf("<ProjectReference", StringComparison.Ordinal);
            var end = code.IndexOf('\n', last, StringComparison.Ordinal) + 1;
            return code.Insert(end, $"    <ProjectReference Include=\"{relative}\" />\n");
        });
        return true;
    }

    public static string ProjectFile(string folder) => Path.Combine(folder, Path.GetFileName(folder) + ".csproj");

    private static void Projects(Workspace files, ModuleFolder module)
    {
        var own = $@"..\Frappe.{module.Name}.";
        string Own(string layer) => $@"{own}{layer}\Frappe.{module.Name}.{layer}.csproj";
        static string Shared(string project) =>
            $@"{Platform}Frappe.Platform.{project}\Frappe.Platform.{project}.csproj";

        files.Create(Path.Combine(module.Source, "Directory.Build.props"), Visibility(module));
        files.Create(ProjectFile(module.Domain), Project([Shared("Domain"), Shared("Primitives")]));
        files.Create(ProjectFile(module.Contracts), Project([Shared("Contracts"), Shared("Primitives")]));
        files.Create(
            ProjectFile(module.Application),
            Project([Own("Domain"), Own("Contracts"), Shared("Application.Abstractions")])
        );
        files.Create(
            ProjectFile(module.Infrastructure),
            Project([Shared("Modules"), Shared("Persistence"), Own("Application"), Own("Domain")])
        );
        files.Create(
            ProjectFile(module.Presentation),
            Project([
                Own("Application"),
                Own("Domain"),
                Own("Contracts"),
                Shared("Http"),
                Shared("Messaging"),
                Shared("Scheduling"),
            ])
        );

        var source = $@"..\..\..\..\src\Modules\{module.Name}\Frappe.{module.Name}.";
        string[] tested =
        [
            @"..\..\..\Platform\Frappe.Platform.Testing\Frappe.Platform.Testing.csproj",
            .. Layers.Select(layer => $@"{source}{layer}\Frappe.{module.Name}.{layer}.csproj"),
        ];
        const string Framework = """    <FrameworkReference Include="Microsoft.AspNetCore.App" />""";
        const string FakeTime = """    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" />""";
        files.Create(ProjectFile(module.UnitTests), Project(tested, Framework, FakeTime));
        files.Create(ProjectFile(module.IntegrationTests), Project(tested, Framework));
    }

    private static void Code(Workspace files, ModuleFolder module)
    {
        var (name, schema) = (module.Name, module.Schema);
        files.Create(
            Path.Combine(module.Infrastructure, $"{name}Module.cs"),
            CodeFile.Write(
                $"Frappe.{name}.Infrastructure",
                ["Frappe.Platform.Modules", Namespaces.Persistence, $"Frappe.{name}.Infrastructure.Persistence"],
                $$"""
                public sealed class {{name}}Module : IModule
                {
                    public string Name => "{{schema}}";

                    public void Register(IModuleBuilder module)
                    {
                        ArgumentNullException.ThrowIfNull(module);
                        module.AddDbContext<{{name}}DbContext>();
                    }
                }
                """
            )
        );
        files.Create(
            Path.Combine(module.Infrastructure, "Persistence", $"{name}DbContext.cs"),
            CodeFile.Write(
                $"Frappe.{name}.Infrastructure.Persistence",
                [Namespaces.Persistence, Namespaces.EntityFramework],
                $$"""
                internal sealed class {{name}}DbContext(DbContextOptions<{{name}}DbContext> options)
                    : ModuleDbContext(options, schema: "{{schema}}");
                """
            )
        );
    }

    private static void Tests(Workspace files, ModuleFolder module)
    {
        var (name, schema) = (module.Name, module.Schema);
        files.Create(
            Path.Combine(module.UnitTests, "ModuleTests.cs"),
            CodeFile.Write(
                $"Frappe.{name}.UnitTests",
                [$"Frappe.{name}.Infrastructure"],
                $$"""
                public sealed class ModuleTests
                {
                    [Test]
                    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
                        await Assert.That(new {{name}}Module().Name).IsEqualTo("{{schema}}");
                }
                """
            )
        );
        files.Create(
            Path.Combine(module.IntegrationTests, $"{name}App.cs"),
            CodeFile.Write(
                $"Frappe.{name}.IntegrationTests",
                [$"Frappe.{name}.Infrastructure", Namespaces.Testing, "TUnit.Core.Interfaces"],
                $$"""
                /// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
                public class {{name}}App() : FrappeApp([new {{name}}Module()]), IAsyncInitializer
                {
                    public Task InitializeAsync() => StartAsync();
                }
                """
            )
        );
        files.Create(
            Path.Combine(module.IntegrationTests, "SchemaTests.cs"),
            CodeFile.Write(
                $"Frappe.{name}.IntegrationTests",
                [],
                $$"""
                [ClassDataSource<{{name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class SchemaTests({{name}}App app)
                {
                    [Test]
                    public async Task Schema_IsMigrated_AndTheRuntimeRoleReachesIt()
                    {
                        var tenant = await app.NewTenantAsync();

                        var waiting = await app.ScalarAsRuntimeAsync<long>(
                            tenant,
                            "SELECT count(*) FROM {{schema}}.outbox_messages WHERE tenant_id = current_setting('app.tenant_id')::uuid"
                        );

                        await Assert.That(waiting).IsEqualTo(0);
                    }
                }
                """
            )
        );
    }

    private static void Register(Workspace files, ModuleFolder module, string owner)
    {
        var (root, name) = (module.Root, module.Name);
        string[] projects =
        [
            module.Application,
            module.Contracts,
            module.Domain,
            module.Infrastructure,
            module.Presentation,
        ];
        string[] tests = [module.IntegrationTests, module.UnitTests];
        files.Change(Path.Combine(root, "Frappe.slnx"), text => AddToSolution(text, root, name, projects, tests));
        files.Create(
            Path.Combine(module.Source, $"Frappe.{name}.slnf"),
            Filter(root, module.Source, [.. projects, .. tests])
        );

        var hosting = Path.Combine(root, "src", "Hosts", "Frappe.Hosting.Modules");
        files.Change(Path.Combine(hosting, "FrappeModules.cs"), text =>
            CodeFile.AddUsing(CodeFile.AddElement(text, "All", $"new {name}Module()"), $"Frappe.{name}.Infrastructure")
        );
        foreach (var project in new[] { module.Infrastructure, module.Presentation })
            AddReference(files, ProjectFile(hosting), ProjectFile(project));

        var github = Path.Combine(root, ".github");
        files.Change(Path.Combine(github, "CODEOWNERS"), text =>
            $"{text.TrimEnd()}\n/src/Modules/{name}/ {owner}\n/tests/Modules/{name}/ {owner}\n"
        );
        files.Change(Path.Combine(github, "labeler.yml"), text => $"""
            {text.TrimEnd()}

            'module: {module.Schema}':
              - changed-files:
                  - any-glob-to-any-file: ['src/Modules/{name}/**', 'tests/Modules/{name}/**']

            """);
        files.Change(Path.Combine(github, "labels.yml"), text =>
            text.Replace(
                "\n# Platform\n",
                $"""
                - name: 'module: {module.Schema}'
                  color: '8957e5'
                  description: "The {name} module"

                # Platform

                """,
                StringComparison.Ordinal
            )
        );
        files.Change(Path.Combine(root, "eng", "commit-scopes.txt"), text => $"{text.TrimEnd()}\n{module.Schema}\n");
    }

    private static string Visibility(ModuleFolder module)
    {
        string[] friends = ["Domain", "Application", "Infrastructure", "Presentation", "UnitTests", "IntegrationTests"];
        var lines = friends.Select(friend => $"    <InternalsVisibleTo Include=\"Frappe.{module.Name}.{friend}\" />");
        return $"""
            <Project>
              <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />

              <!-- A module's internals are visible only among its own projects and its test projects. -->
              <ItemGroup>
            {string.Join('\n', lines)}
              </ItemGroup>
            </Project>

            """;
    }

    private static string Project(IEnumerable<string> references, params string[] others)
    {
        var first = others.Length == 0 ? string.Empty : $"  <ItemGroup>\n{string.Join('\n', others)}\n  </ItemGroup>\n";
        var lines = references.Select(reference => $"    <ProjectReference Include=\"{reference}\" />\n");
        return $"<Project Sdk=\"Microsoft.NET.Sdk\">\n{first}  <ItemGroup>\n{string.Concat(lines)}  </ItemGroup>\n</Project>\n";
    }

    private static string AddToSolution(string text, string root, string name, string[] projects, string[] tests)
    {
        var solution = XElement.Parse(text);
        Add("/src/Modules/", []);
        Add($"/src/Modules/{name}/", projects);
        Add("/tests/Modules/", []);
        Add($"/tests/Modules/{name}/", tests);
        return solution + "\n";

        void Add(string folder, string[] members)
        {
            if (
                solution
                    .Elements("Folder")
                    .Any(one => string.Equals((string?)one.Attribute("Name"), folder, StringComparison.Ordinal))
            )
                return;

            XElement added = new("Folder", new XAttribute("Name", folder));
            added.Add(
                members.Select(member => new XElement(
                    "Project",
                    new XAttribute("Path", Slashed(root, ProjectFile(member)))
                ))
            );
            var next = solution
                .Elements("Folder")
                .FirstOrDefault(one => string.CompareOrdinal((string?)one.Attribute("Name"), folder) > 0);
            if (next is null)
                solution.Add(added);
            else
                next.AddBeforeSelf(added);
        }
    }

    private static string Filter(string root, string folder, string[] projects)
    {
        var lines = projects.Select(project => $"      \"{Slashed(root, ProjectFile(project))}\"");
        return $$"""
            {
              "solution": {
                "path": "{{Slashed(folder, Path.Combine(root, "Frappe.slnx"))}}",
                "projects": [
            {{string.Join(",\n", lines)}}
                ]
              }
            }

            """;
    }

    private static string Slashed(string from, string to) => Path.GetRelativePath(from, to).Replace('\\', '/');
}
