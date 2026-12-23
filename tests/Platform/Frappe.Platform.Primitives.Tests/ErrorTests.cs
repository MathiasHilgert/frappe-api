using TUnit.Assertions.Enums;

namespace Frappe.Platform.Primitives.Tests;

public sealed class ErrorTests
{
    [Test]
    [Arguments(ErrorKind.Validation)]
    [Arguments(ErrorKind.NotFound)]
    [Arguments(ErrorKind.Conflict)]
    [Arguments(ErrorKind.BusinessRule)]
    [Arguments(ErrorKind.Unavailable)]
    [Arguments(ErrorKind.TooSoon)]
    [Arguments(ErrorKind.Forbidden)]
    public async Task Factory_ForEachKind_CarriesCodeMessageAndKind(ErrorKind kind)
    {
        const string Code = "platform.sample.sample";
        const string Message = "A sample error.";

        var error = kind switch
        {
            ErrorKind.Validation => Error.Validation(Code, Message),
            ErrorKind.NotFound => Error.NotFound(Code, Message),
            ErrorKind.Conflict => Error.Conflict(Code, Message),
            ErrorKind.BusinessRule => Error.BusinessRule(Code, Message),
            ErrorKind.Unavailable => Error.Unavailable(Code, Message),
            ErrorKind.TooSoon => Error.TooSoon(Code, Message, TimeSpan.FromSeconds(30)),
            ErrorKind.Forbidden => Error.Forbidden(Code, Message),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        await Assert.That(error.Code).IsEqualTo(Code);
        await Assert.That(error.Message).IsEqualTo(Message);
        await Assert.That(error.Kind).IsEqualTo(kind);
        await Assert.That(error.FieldErrors).IsEmpty();
        await Assert
            .That(error.RetryAfter)
            .IsEqualTo(kind == ErrorKind.TooSoon ? TimeSpan.FromSeconds(30) : (TimeSpan?)null);
    }

    [Test]
    public async Task ErrorKind_Always_IsTheClosedSetOfSeven()
    {
        var kinds = Enum.GetNames<ErrorKind>();

        await Assert
            .That(kinds)
            .IsEquivalentTo(
                ["Validation", "NotFound", "Conflict", "BusinessRule", "Unavailable", "TooSoon", "Forbidden"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Validation_WithFieldErrors_CarriesEveryFieldError()
    {
        FieldError[] fields =
        [
            new("name", "platform.name.blank", "Name cannot be blank."),
            new("parts[2].quantity", "platform.quantity.out_of_range", "Quantity must be between 1 and 100."),
        ];

        var error = Error.Validation(fields);

        await Assert.That(error.Code).IsEqualTo(Error.InvalidRequestCode);
        await Assert.That(error.Kind).IsEqualTo(ErrorKind.Validation);
        await Assert.That(error.FieldErrors).IsEquivalentTo(fields, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Validation_WithNoFieldErrors_Throws()
    {
        var create = () => Error.Validation([]);

        await Assert.That(create).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task Factory_WithBlankCode_Throws()
    {
#pragma warning disable FRAPPE1002 // The test proves the runtime guard for a code the analyzer already rejects.
        var create = () => Error.Conflict(" ", "A message.");
#pragma warning restore FRAPPE1002

        await Assert.That(create).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task Equals_SameCodeMessageAndKind_IsEqual()
    {
        var first = Error.Conflict("platform.sample.archived", "Widget is archived.");

        var second = Error.Conflict("platform.sample.archived", "Widget is archived.");

        await Assert.That(first).IsEqualTo(second);
    }
}
