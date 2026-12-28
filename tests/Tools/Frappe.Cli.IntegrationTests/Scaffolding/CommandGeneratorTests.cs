using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

/// <summary>What a command leaves outside its code. The code it generates is built and tested by <c>check-scaffold.sh</c>.</summary>
public sealed class CommandGeneratorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("frappe-new-").FullName;

    /// <summary>The audit shows the new field to whoever reads it, so it needs a name in every language.</summary>
    [Test]
    public async Task FieldThatACommandAdds_HasItsTextForTheAudit_AndTheSpanishOneIsLeftForAPerson()
    {
        Workspace files = new(_root);
        ModuleFolder module = new(_root, "Catalogue");
        var order = Aggregate.Of(module, "Order");
        files.Create(order.File, "internal sealed class Order { public string Name { get; } }");

        CommandGenerator.AddToAggregate(files, UseCase.Of(order, "ServeOrder"));

        var english = files.Read(Path.Combine(module.Application, "CatalogueAuditTexts.resx"));
        var spanish = files.Read(Path.Combine(module.Application, "CatalogueAuditTexts.es.resx"));
        await Assert.That(english).Contains("<data name=\"field.order.served_at\"");
        await Assert.That(english).Contains("<value>Served at</value>");
        await Assert.That(spanish).Contains("<value>[es] Served at</value>");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
