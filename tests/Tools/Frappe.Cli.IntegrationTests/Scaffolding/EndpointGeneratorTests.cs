using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

/// <summary>
/// Which route an endpoint gets: what happens to something is a noun, and only a person knows it. What is generated is
/// built and tested by <c>check-scaffold.sh</c>.
/// </summary>
public sealed class EndpointGeneratorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("frappe-new-").FullName;

    private static Field Id => new("OrderId", "OrderId", FieldKind.Id, "Guid", Namespace: null);

    private Aggregate Order => Aggregate.Of(new ModuleFolder(_root, "Sales"), "Order");

    [Test]
    [Arguments("ServeOrder", "Service", "/orders/{orderId}/service")]
    [Arguments("AssignOrder", "WaiterAssignment", "/orders/{orderId}/waiter-assignment")]
    public async Task Change_IsRouted_ByTheNounOfWhatHappens(string name, string noun, string route)
    {
        Workspace files = new(_root);

        EndpointGenerator.Generate(files, Change(name) with { Noun = noun });

        await Assert.That(Written(files, name + "Endpoint.cs")).Contains($"\"{route}\"");
        await Assert
            .That(Written(files, name + "EndpointTests.cs"))
            .Contains(route[1..].Replace("{orderId}", "{id.Value}", StringComparison.Ordinal));
    }

    [Test]
    [Arguments(null, "--noun")]
    [Arguments("the service", "PascalCase")]
    [Arguments("service", "PascalCase")]
    public async Task Change_WithoutANoun_IsRefused_SayingHowToGiveIt(string? noun, string reason)
    {
        Workspace files = new(_root);

        var exception = await Assert
            .That(() => EndpointGenerator.Generate(files, Change("ServeOrder") with { Noun = noun }))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains(reason);
        await Assert.That(files.Find(_root, "ServeOrder*.cs")).IsEmpty();
    }

    [Test]
    public async Task Noun_OfWhatIsNoChange_IsRefused()
    {
        Workspace files = new(_root);
        var creation = new Message(Order, "PlaceOrder", IsQuery: false, "Result<OrderId>", "sales.order.place", []);
        var query = new Message(Order, "GetOrder", IsQuery: true, "Result<OrderDetails>", "sales.order.read", [Id]);

        foreach (var message in new[] { creation, query })
        {
            var exception = await Assert
                .That(() => EndpointGenerator.Generate(files, message with { Noun = "Service" }))
                .Throws<InvalidOperationException>();
            await Assert.That(exception!.Message).Contains("--noun");
        }
    }

    [Test]
    public async Task CommandOfThePlatform_HasNoRoute_SoItTakesNoNoun()
    {
        Workspace files = new(_root);
        files.Create(Order.File, "internal sealed class Order;");

        var exception = await Assert
            .That(() => CommandGenerator.Generate(files, UseCase.Of(Order, "CloseOrder"), isSystem: true, "Closure"))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains("--noun");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private Message Change(string name) => new(Order, name, IsQuery: false, "Result", "sales.order.change", [Id]);

    private string Written(Workspace files, string name) => files.Read(files.Find(_root, name).Single());
}
