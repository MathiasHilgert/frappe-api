using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

/// <summary>
/// What a generator refuses, and that a refusal writes nothing. What it generates is built and tested by
/// <c>eng/scripts/check-scaffold.sh</c>.
/// </summary>
public sealed class ModuleGeneratorTests : IDisposable
{
    private static readonly string[] Wired =
    [
        "Frappe.slnx",
        ".github/CODEOWNERS",
        ".github/labeler.yml",
        ".github/labels.yml",
        "eng/commit-scopes.txt",
        "src/Hosts/Frappe.Hosting.Modules/FrappeModules.cs",
        "src/Hosts/Frappe.Hosting.Modules/Frappe.Hosting.Modules.csproj",
    ];

    private readonly string _root = Directory.CreateTempSubdirectory("frappe-new-").FullName;

    public ModuleGeneratorTests()
    {
        var repository = RepositoryRoot();
        foreach (var file in Wired)
        {
            var copy = Path.Combine(_root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(Path.Combine(repository, file), copy);
        }
    }

    [Test]
    public async Task Module_IsWiredIntoEveryListThatNamesModules()
    {
        Workspace files = new(_root);

        ModuleGenerator.Generate(files, "Deliveries", "@frappe/deliveries");

        foreach (var file in Wired)
        {
            var text = files.Read(Path.Combine(_root, file));
            await Assert.That(text).Contains("deliveries", StringComparison.OrdinalIgnoreCase);
        }
    }

    [Test]
    [Arguments("orders", "@frappe/orders")]
    [Arguments("../Orders", "@frappe/orders")]
    [Arguments("Platform", "@frappe/orders")]
    [Arguments("Widgets", "@frappe/orders")]
    [Arguments("Orders", "frappe/orders")]
    [Arguments("Orders", "@")]
    public async Task NameOrOwnerThatCannotBe_IsRefused(string name, string owner) =>
        await Assert.That(() => ModuleGenerator.Generate(new(_root), name, owner)).Throws<InvalidOperationException>();

    [Test]
    public async Task ModuleThatExists_IsNeverOverwritten()
    {
        Directory.CreateDirectory(Path.Combine(_root, "src", "Modules", "Deliveries"));

        await Assert
            .That(() => ModuleGenerator.Generate(new(_root), "Deliveries", "@frappe/deliveries"))
            .Throws<InvalidOperationException>()
            .WithMessage("The module 'Deliveries' already exists.", StringComparison.Ordinal);
    }

    [Test]
    public async Task FileThatExists_IsNeverOverwritten_AndNothingElseIsWritten()
    {
        var existing = Path.Combine(_root, "mine.cs");
        await File.WriteAllTextAsync(existing, "mine");
        Workspace files = new(_root);
        files.Create(Path.Combine(_root, "other.cs"), "generated");

        await Assert.That(() => files.Create(existing, "generated")).Throws<InvalidOperationException>();

        await Assert.That(await File.ReadAllTextAsync(existing)).IsEqualTo("mine");
        await Assert.That(File.Exists(Path.Combine(_root, "other.cs"))).IsFalse();
    }

    [Test]
    [Arguments("PlaceOrder", null, "Place", "OrderPlaced", "orders.order.place", "orders.order.placed")]
    [Arguments(
        "ChangeOrderTable",
        null,
        "ChangeTable",
        "OrderTableChanged",
        "orders.order.change_table",
        "orders.order.table_changed"
    )]
    [Arguments("FeedOrder", "OrderFed", "Feed", "OrderFed", "orders.order.feed", "orders.order.fed")]
    public async Task UseCase_GivesEveryNameThatFollowsFromIt(
        string name,
        string? domainEvent,
        string verb,
        string raised,
        string permission,
        string contract
    )
    {
        var order = Aggregate.Of(new ModuleFolder(_root, "Orders"), "Order");

        var useCase = UseCase.Of(order, name, domainEvent);

        await Assert.That(useCase.Verb).IsEqualTo(verb);
        await Assert.That(useCase.Event).IsEqualTo(raised);
        await Assert.That(useCase.Permission).IsEqualTo(permission);
        await Assert.That(useCase.EventName).IsEqualTo(contract);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Frappe.slnx")))
                return folder.FullName;
        }

        throw new InvalidOperationException("The repository was not found.");
    }
}
