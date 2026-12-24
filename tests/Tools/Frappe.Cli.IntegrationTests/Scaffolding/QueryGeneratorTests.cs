using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

/// <summary>Which names a query may have. What it generates is built and tested by <c>check-scaffold.sh</c>.</summary>
public sealed class QueryGeneratorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("frappe-new-").FullName;

    [Test]
    [Arguments("Order", "ListOrders")]
    [Arguments("Order", "ListOpenOrders")]
    [Arguments("Country", "ListCountries")]
    [Arguments("Country", "ListSupportedCountries")]
    public async Task List_IsNamedAfterThePluralOfItsAggregate(string aggregate, string name)
    {
        Workspace files = new(_root);
        var described = Described(files, aggregate);

        QueryGenerator.Generate(files, described, name, Paging.Offset);

        await Assert.That(files.Find(_root, name + "Endpoint.cs")).Count().IsEqualTo(1);
    }

    /// <summary>The audit calls it by its name in English, and waits for a person to say it in Spanish.</summary>
    [Test]
    public async Task Query_HasItsTextForTheAudit_AndTheSpanishOneIsLeftForAPerson()
    {
        Workspace files = new(_root);
        ModuleFolder module = new(_root, "Catalogue");

        QueryGenerator.Generate(files, Described(files, "Order"), "ListOpenOrders", Paging.Cursor);

        var english = files.Read(Path.Combine(module.Application, "CatalogueAuditTexts.resx"));
        var spanish = files.Read(Path.Combine(module.Application, "CatalogueAuditTexts.es.resx"));
        await Assert.That(english).Contains("<data name=\"action.list_open_orders\"");
        await Assert.That(english).Contains("<value>List open orders</value>");
        await Assert.That(spanish).Contains("<value>[es] List open orders</value>");
    }

    [Test]
    [Arguments("FindOrder", "must start with Get")]
    [Arguments("GetOrder", "has no pages")]
    [Arguments("ListDishes", "names what it reads")]
    public async Task NumberedQuery_ThatCannotBe_IsRefused_SayingWhy(string name, string reason)
    {
        Workspace files = new(_root);
        var order = Described(files, "Order");

        var exception = await Assert
            .That(() => QueryGenerator.Generate(files, order, name, Paging.Offset))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains(reason);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private Aggregate Described(Workspace files, string name)
    {
        var aggregate = Aggregate.Of(new ModuleFolder(_root, "Catalogue"), name);
        files.Create(aggregate.File, $"internal sealed class {name} {{ public string Name {{ get; }} }}");
        return aggregate;
    }
}
