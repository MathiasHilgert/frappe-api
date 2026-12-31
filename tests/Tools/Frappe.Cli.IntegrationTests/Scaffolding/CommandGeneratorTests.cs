using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

/// <summary>What a command leaves outside its code. The code it generates is built and tested by <c>check-scaffold.sh</c>.</summary>
public sealed class CommandGeneratorTests : IDisposable
{
    private const string Context = "internal sealed class CatalogueDbContext { public string Name { get; } }";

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

    /// <summary>Its errors are answered to people, so each one says what happened in every language.</summary>
    [Test]
    public async Task NewAggregate_HasATitleForEachOfItsErrors_AndTheSpanishOneIsLeftForAPerson()
    {
        Workspace files = new(_root);
        ModuleFolder module = new(_root, "Catalogue");
        var item = Aggregate.Of(module, "PriceList");
        files.Create(Path.Combine(module.Infrastructure, "Persistence", "CatalogueDbContext.cs"), Context);

        AggregateGenerator.Generate(files, UseCase.Of(item, "OpenPriceList"));

        var english = files.Read(Path.Combine(module.Application, "CatalogueErrorTexts.resx"));
        var spanish = files.Read(Path.Combine(module.Application, "CatalogueErrorTexts.es.resx"));
        await Assert.That(english).Contains("<data name=\"catalogue.price_list.not_found\"");
        await Assert.That(english).Contains("<value>The price list was not found</value>");
        await Assert.That(english).Contains("<data name=\"catalogue.price_list_name.blank\"");
        await Assert.That(english).Contains("<data name=\"catalogue.price_list_name.too_long\"");
        await Assert.That(spanish).Contains("<value>[es] The price list was not found</value>");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
