using TUnit.Assertions.Enums;

namespace Frappe.Results.UnitTests;

/// <summary>S3 and S4: a failure propagates in one statement, keeps its errors, and the error kinds are closed.</summary>
public sealed class ResultTests
{
    [Test]
    public async Task A_failure_propagates_to_a_result_of_another_type_in_one_statement()
    {
        // Arrange
        Result<int> placed = new NotFoundError("sample.order.not_found", ("orderId", 7));

        // Act
        var answered = Answer(placed);

        // Assert
        await Assert.That(answered is Failure { Errors: [NotFoundError { Code: "sample.order.not_found" }] }).IsTrue();
    }

    [Test]
    public async Task A_failure_propagates_to_a_result_without_a_value_in_one_statement()
    {
        // Arrange
        Result<int> placed = new RuleViolationError("sample.order.closed");

        // Act
        var answered = Cancel(placed);

        // Assert
        await Assert.That(answered is Failure { Errors: [RuleViolationError { Code: "sample.order.closed" }] }).IsTrue();
    }

    [Test]
    public async Task A_value_converts_to_a_successful_result()
    {
        // Arrange
        Result<int> placed = 7;

        // Act
        var answered = Cancel(placed);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(placed is 7).IsTrue();
            await Assert.That(answered is Failure).IsFalse();
        }
    }

    [Test]
    public async Task An_error_converts_to_a_failed_result()
    {
        // Act
        Result answered = new NotFoundError("sample.order.not_found");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(answered is Failure).IsTrue();
            await Assert.That(answered is Failure { Errors: [NotFoundError { Code: "sample.order.not_found" }] }).IsTrue();
        }
    }

    [Test]
    public async Task A_failure_keeps_every_error_in_order()
    {
        // Arrange
        Error[] errors =
        [
            new InvalidValueError("sample.order.quantity", ("min", 1)),
            new RuleViolationError("sample.order.closed"),
            new NotFoundError("sample.order.not_found"),
        ];

        // Act
        Result answered = new Failure(errors);

        // Assert
        await Assert.That((answered is Failure failure ? failure.Errors : []).Select(e => e.Code))
            .IsEquivalentTo(["sample.order.quantity", "sample.order.closed", "sample.order.not_found"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_failure_without_errors_throws()
    {
        // Act
        var thrown = Assert.Throws<ArgumentException>(() => _ = new Failure([]));

        // Assert
        await Assert.That(thrown.ParamName).IsEqualTo("errors");
    }

    [Test]
    [Arguments(0, "not_found")]
    [Arguments(1, "invalid_value")]
    [Arguments(2, "rule_violation")]
    public async Task A_switch_over_the_error_kinds_needs_no_default_arm(int kind, string expected)
    {
        // Arrange
        Error[] errors =
        [
            new NotFoundError("sample.order.not_found"),
            new InvalidValueError("sample.order.quantity", ("min", 1)),
            new RuleViolationError("sample.order.closed"),
        ];

        // Act
        var name = errors[kind] switch
        {
            NotFoundError => "not_found",
            InvalidValueError => "invalid_value",
            RuleViolationError => "rule_violation",
        };

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    public async Task An_error_keeps_its_code_and_parameters()
    {
        // Act
        Error error = new InvalidValueError("sample.order.quantity", ("min", 1), ("max", 10));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(error.Code).IsEqualTo("sample.order.quantity");
            await Assert.That(error.Parameters["min"]).IsEqualTo(1);
            await Assert.That(error.Parameters["max"]).IsEqualTo(10);
        }
    }

    [Test]
    public async Task Value_returns_the_value_of_a_successful_result()
    {
        // Arrange
        Result<int> placed = 7;

        // Act
        var value = placed.Value;

        // Assert
        await Assert.That(value).IsEqualTo(7);
    }

    [Test]
    public async Task Value_of_a_failed_result_throws_naming_the_first_error_code()
    {
        // Arrange
        Result<int> placed = new NotFoundError("sample.order.not_found");

        // Act
        var thrown = Assert.Throws<InvalidOperationException>(() => _ = placed.Value);

        // Assert
        await Assert.That(thrown.Message).Contains("sample.order.not_found");
    }

    [Test]
    public async Task A_failure_copies_its_errors()
    {
        // Arrange
        List<Error> errors = [new NotFoundError("sample.order.not_found")];
        var failure = new Failure(errors);

        // Act
        errors.Add(new RuleViolationError("sample.order.closed"));

        // Assert
        await Assert.That(failure.Errors.Select(e => e.Code)).IsEquivalentTo(["sample.order.not_found"]);
    }

    [Test]
    public async Task A_failure_with_a_null_error_throws()
    {
        // Act
        var thrown = Assert.Throws<ArgumentException>(() => _ = new Failure([null!]));

        // Assert
        await Assert.That(thrown.ParamName).IsEqualTo("errors");
    }

    [Test]
    public async Task A_null_error_does_not_convert_to_a_result()
    {
        // Arrange
        Error error = null!;

        // Act
        var thrown = Assert.Throws<ArgumentNullException>(() => { Result _ = error; });

        // Assert
        await Assert.That(thrown.ParamName).IsEqualTo("error");
    }

    [Test]
    public async Task A_null_error_does_not_convert_to_a_result_of_a_value()
    {
        // Arrange
        Error error = null!;

        // Act
        var thrown = Assert.Throws<ArgumentNullException>(() => { Result<int> _ = error; });

        // Assert
        await Assert.That(thrown.ParamName).IsEqualTo("error");
    }

    [Test]
    public async Task A_duplicate_parameter_name_throws_naming_the_parameter_and_the_code()
    {
        // Act
        var thrown = Assert.Throws<ArgumentException>(() => _ = new InvalidValueError("sample.order.quantity", ("min", 1), ("min", 2)));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(thrown.Message).Contains("min");
            await Assert.That(thrown.Message).Contains("sample.order.quantity");
        }
    }

    [Test]
    public async Task Errors_of_the_same_kind_code_and_parameters_are_equal()
    {
        // Arrange
        var left = new InvalidValueError("sample.order.quantity", ("min", 1), ("allowed", new[] { 1, 2 }));
        var right = new InvalidValueError("sample.order.quantity", ("allowed", new[] { 1, 2 }), ("min", 1));

        // Act
        var equal = left.Equals(right);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(equal).IsTrue();
            await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
        }
    }

    [Test]
    public async Task Errors_with_a_different_parameter_value_differ()
    {
        // Arrange
        var left = new InvalidValueError("sample.order.quantity", ("min", 1));
        var right = new InvalidValueError("sample.order.quantity", ("min", 2));

        // Act
        var equal = left.Equals(right);

        // Assert
        await Assert.That(equal).IsFalse();
    }

    [Test]
    public async Task Errors_of_a_different_kind_differ()
    {
        // Arrange
        Error left = new InvalidValueError("sample.order.closed");
        Error right = new RuleViolationError("sample.order.closed");

        // Act
        var equal = left.Equals(right);

        // Assert
        await Assert.That(equal).IsFalse();
    }

    private static Result<string> Answer(Result<int> placed)
    {
        if (placed is Failure failure)
        {
            return failure;
        }

        return "placed";
    }

    private static Result Cancel(Result<int> placed)
    {
        if (placed is Failure failure)
        {
            return failure;
        }

        return Result.Success();
    }
}
