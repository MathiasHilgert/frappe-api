namespace Frappe.Platform.Primitives.Tests;

public sealed class ResultTests
{
    private static readonly Error NotFound = Error.NotFound("platform.sample.not_found", "Widget was not found.");

    [Test]
    public async Task Success_Always_IsSuccessful()
    {
        var result = Result.Success;

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.IsFailure).IsFalse();
    }

    [Test]
    public async Task Error_OfSuccessfulResult_Throws()
    {
        var result = Result.Success;

        var read = () => result.Error;

        await Assert.That(read).ThrowsExactly<InvalidOperationException>();
    }

    [Test]
    public async Task ImplicitConversion_FromError_IsFailureWithThatError()
    {
        Result result = NotFound;

        var error = result.Error;

        await Assert.That(result.IsFailure).IsTrue();
        await Assert.That(error).IsEqualTo(NotFound);
    }

    [Test]
    public async Task ImplicitConversion_FromValue_IsSuccessWithThatValue()
    {
        Result<int> result = 42;

        var value = result.Value;

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(value).IsEqualTo(42);
    }

    [Test]
    public async Task ImplicitConversion_FromErrorToTypedResult_IsFailureWithThatError()
    {
        Result<int> result = NotFound;

        var error = result.Error;

        await Assert.That(result.IsFailure).IsTrue();
        await Assert.That(error).IsEqualTo(NotFound);
    }

    [Test]
    public async Task Value_OfFailedResult_ThrowsNamingTheErrorCode()
    {
        Result<int> result = NotFound;

        var read = () => result.Value;

        await Assert
            .That(read)
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining(NotFound.Code, StringComparison.Ordinal);
    }

    [Test]
    public async Task Error_OfSuccessfulTypedResult_Throws()
    {
        Result<int> result = 42;

        var read = () => result.Error;

        await Assert.That(read).ThrowsExactly<InvalidOperationException>();
    }

    [Test]
    public async Task Of_NullValueOfNullableType_IsSuccess()
    {
        var result = Result.Of<string?>(null);

        var value = result.Value;

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(value).IsNull();
    }

    [Test]
    public async Task ConditionalExpression_WithErrorAndValue_ConvertsToTypedResult()
    {
        var missing = Find(exists: false);
        var present = Find(exists: true);

        var results = (missing, present);

        await Assert.That(results.missing.IsFailure).IsTrue();
        await Assert.That(results.present.Value).IsEqualTo("widget");
    }

    [Test]
    public async Task Failure_WithNullError_Throws()
    {
        var create = () => Result.Failure(null!);

        var createTyped = () => Result.Failure<int>(null!);

        await Assert.That(create).ThrowsExactly<ArgumentNullException>();
        await Assert.That(createTyped).ThrowsExactly<ArgumentNullException>();
    }

    private static Result<string> Find(bool exists)
    {
        var found = exists ? "widget" : null;
        return found is null ? NotFound : found;
    }
}
