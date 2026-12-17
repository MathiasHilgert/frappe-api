using Frappe.Widgets.Domain.Ledger;

namespace Frappe.Widgets.UnitTests.Widgets;

public sealed class ValueObjectTests
{
    [Test]
    public async Task WidgetName_WithSurroundingSpaces_IsTrimmed()
    {
        var result = WidgetName.Create("  Sprocket ");

        await Assert.That(result.Value.Value).IsEqualTo("Sprocket");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task WidgetName_WhenBlank_ReturnsBlank(string? value)
    {
        var result = WidgetName.Create(value);

        await Assert.That(result.Error.Code).IsEqualTo(WidgetName.BlankCode);
    }

    [Test]
    public async Task WidgetName_AtItsMaxLength_IsValid()
    {
        var result = WidgetName.Create(new string('x', WidgetName.MaxLength));

        await Assert.That(result.IsSuccess).IsTrue();
    }

    [Test]
    public async Task WidgetName_LongerThanMaxLength_ReturnsTooLong()
    {
        var result = WidgetName.Create(new string('x', WidgetName.MaxLength + 1));

        await Assert.That(result.Error.Code).IsEqualTo(WidgetName.TooLongCode);
    }

    [Test]
    [Arguments(Quantity.Min)]
    [Arguments(Quantity.Max)]
    public async Task Quantity_AtItsLimits_IsValid(int value)
    {
        var result = Quantity.Create(value);

        await Assert.That(result.Value.Value).IsEqualTo(value);
    }

    [Test]
    [Arguments(Quantity.Min - 1)]
    [Arguments(Quantity.Max + 1)]
    public async Task Quantity_OutsideItsLimits_ReturnsOutOfRange(int value)
    {
        var result = Quantity.Create(value);

        await Assert.That(result.Error.Code).IsEqualTo(Quantity.OutOfRangeCode);
    }

    [Test]
    [Arguments(" a@b ", "a@b")]
    [Arguments("ada@example.com", "ada@example.com")]
    public async Task ContactEmail_WithSomethingAroundTheAt_IsTrimmedAndValid(string value, string expected)
    {
        var result = ContactEmail.Create(value);

        await Assert.That(result.Value.Value).IsEqualTo(expected);
    }

    [Test]
    [Arguments(null)]
    [Arguments("ada")]
    [Arguments("@example.com")]
    [Arguments("ada@")]
    public async Task ContactEmail_WithNothingAroundTheAt_ReturnsInvalid(string? value)
    {
        var result = ContactEmail.Create(value);

        await Assert.That(result.Error.Code).IsEqualTo(ContactEmail.InvalidCode);
    }

    [Test]
    [Arguments(ContactEmail.MaxLength, true)]
    [Arguments(ContactEmail.MaxLength + 1, false)]
    public async Task ContactEmail_IsValidUpToItsMaxLength(int length, bool valid)
    {
        var result = ContactEmail.Create("a@" + new string('b', length - 2));

        await Assert.That(result.IsSuccess).IsEqualTo(valid);
    }

    [Test]
    [Arguments(1, true)]
    [Arguments(PhotoFormat.MaxLength, true)]
    [Arguments(0, false)]
    [Arguments(PhotoFormat.MaxLength + 1, false)]
    public async Task PhotoFormat_IsValidWithinItsLength(long length, bool valid)
    {
        var result = PhotoFormat.Create("image/png", length);

        await Assert.That(result.IsSuccess).IsEqualTo(valid);
        if (!valid)
            await Assert.That(result.Error.Code).IsEqualTo(PhotoFormat.LengthOutOfRangeCode);
    }

    [Test]
    [Arguments(null)]
    [Arguments("image/gif")]
    [Arguments("IMAGE/PNG")]
    public async Task PhotoFormat_OfAnotherType_ReturnsUnsupportedType(string? contentType)
    {
        var result = PhotoFormat.Create(contentType, 1);

        await Assert.That(result.Error.Code).IsEqualTo(PhotoFormat.UnsupportedTypeCode);
    }

    [Test]
    [Arguments(1, true)]
    [Arguments(LedgerKind.MaxLength, true)]
    [Arguments(0, false)]
    [Arguments(LedgerKind.MaxLength + 1, false)]
    public async Task LedgerKind_IsValidWithinItsLength(int length, bool valid)
    {
        var result = LedgerKind.Create(new string('x', length));

        await Assert.That(result.IsSuccess).IsEqualTo(valid);
    }

    [Test]
    public async Task LedgerKind_OfSeveralWords_ReturnsInvalid()
    {
        var result = LedgerKind.OfStatus("being moved");

        await Assert.That(result.Error.Code).IsEqualTo(LedgerKind.InvalidCode);
    }

    [Test]
    public async Task FromStorage_WithValueThatNoLongerPassesValidation_StillRehydrates()
    {
        var quantity = Quantity.FromStorage(Quantity.Max + 50);

        await Assert.That(quantity.Value).IsEqualTo(Quantity.Max + 50);
    }

    [Test]
    public async Task WidgetId_FromRouteText_ParsesAndRejects()
    {
        var id = WidgetId.New();

        var parsed = WidgetId.TryParse(id.Value.ToString(), provider: null, out var roundTripped);
        var rejected = WidgetId.TryParse("not-an-id", provider: null, out _);

        await Assert.That(parsed).IsTrue();
        await Assert.That(roundTripped).IsEqualTo(id);
        await Assert.That(rejected).IsFalse();
    }
}
