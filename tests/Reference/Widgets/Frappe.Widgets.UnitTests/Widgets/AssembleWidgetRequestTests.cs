using Frappe.Platform.Http;
using Frappe.Widgets.Presentation.Widgets.AssembleWidget;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Widgets;

public sealed class AssembleWidgetRequestTests
{
    [Test]
    public async Task ToCommand_WithValidBody_BuildsTheCommand()
    {
        var request = new AssembleWidgetRequest("Sprocket", [new("Bolt", 4), new("Nut", 8)]);

        var command = request.ToCommand();

        await Assert.That(command.Value.Name.Value).IsEqualTo("Sprocket");
        await Assert
            .That(command.Value.Parts.Select(part => part.Quantity.Value))
            .IsEquivalentTo([4, 8], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ToCommand_WithSeveralInvalidFields_ReturnsEveryErrorWithItsPath()
    {
        var request = new AssembleWidgetRequest(" ", [new("Bolt", 4), new(string.Empty, 0), new("Nut", 500)]);

        var command = request.ToCommand();

        var errors = command.Error.FieldErrors.Select(error => (error.Field, error.Code));
        await Assert.That(command.Error.Kind).IsEqualTo(ErrorKind.Validation);
        await Assert
            .That(errors)
            .IsEquivalentTo(
                [
                    ("name", WidgetName.BlankCode),
                    ("parts[1].name", WidgetName.BlankCode),
                    ("parts[1].quantity", Quantity.OutOfRangeCode),
                    ("parts[2].quantity", Quantity.OutOfRangeCode),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task ToCommand_WithMissingList_ReportsTheFieldAsRequired()
    {
        var request = new AssembleWidgetRequest("Sprocket", Parts: null!);

        var command = request.ToCommand();

        var error = command.Error.FieldErrors.Single();
        await Assert.That((error.Field, error.Code)).IsEqualTo(("parts", RequestErrors.FieldRequiredCode));
    }

    [Test]
    public async Task ToCommand_WithNullElement_ReportsTheElementAsRequired()
    {
        var request = new AssembleWidgetRequest("Sprocket", [new("Bolt", 4), null!]);

        var command = request.ToCommand();

        var error = command.Error.FieldErrors.Single();
        await Assert.That((error.Field, error.Code)).IsEqualTo(("parts[1]", RequestErrors.FieldRequiredCode));
    }
}
