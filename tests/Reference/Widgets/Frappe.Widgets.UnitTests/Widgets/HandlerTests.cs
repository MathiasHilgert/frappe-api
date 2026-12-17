using Microsoft.Extensions.Time.Testing;

namespace Frappe.Widgets.UnitTests.Widgets;

public sealed class HandlerTests
{
    [Test]
    public async Task AssembleWidget_WithFreeName_StagesTheWidgetAndReturnsItsId()
    {
        var widgets = new FakeWidgetRepository();
        var handler = new AssembleWidgetHandler(widgets, new FakeTimeProvider(WidgetBuilder.Now));

        var result = await handler.Handle(
            new AssembleWidget(WidgetBuilder.Name("Sprocket"), [WidgetBuilder.Part()]),
            CancellationToken.None
        );

        await Assert.That(widgets.Staged.Single().Id).IsEqualTo(result.Value);
    }

    [Test]
    public async Task AssembleWidget_WhenNameIsTaken_ReturnsNameTaken()
    {
        var widgets = new FakeWidgetRepository();
        widgets.Add(new WidgetBuilder().Named("Sprocket").Build());
        var handler = new AssembleWidgetHandler(widgets, new FakeTimeProvider());

        var result = await handler.Handle(
            new AssembleWidget(WidgetBuilder.Name("Sprocket"), [WidgetBuilder.Part()]),
            CancellationToken.None
        );

        await Assert.That(result.Error).IsEqualTo(WidgetErrors.NameTaken);
    }

    [Test]
    public async Task ArchiveWidget_WhenWidgetDoesNotExist_ReturnsNotFound()
    {
        var handler = new ArchiveWidgetHandler(new FakeWidgetRepository(), new FakeTimeProvider());

        var result = await handler.Handle(new ArchiveWidget(WidgetId.New()), CancellationToken.None);

        await Assert.That(result.Error.Code).IsEqualTo("widgets.widget.not_found");
    }

    [Test]
    public async Task GetWidget_WhenWidgetDoesNotExist_ReturnsNotFound()
    {
        var handler = new GetWidgetHandler(new FakeGetWidgetQueryService());

        var result = await handler.Handle(new GetWidget(WidgetId.New()), CancellationToken.None);

        await Assert.That(result.Error.Kind).IsEqualTo(ErrorKind.NotFound);
    }

    [Test]
    public async Task GetWidget_WhenWidgetExists_ReturnsItsResponse()
    {
        var id = WidgetId.New();
        var response = new WidgetResponse(id.Value, "Sprocket", "active", "none", 1, []);
        var handler = new GetWidgetHandler(new FakeGetWidgetQueryService(response));

        var result = await handler.Handle(new GetWidget(id), CancellationToken.None);

        await Assert.That(result.Value).IsEqualTo(response);
    }
}
