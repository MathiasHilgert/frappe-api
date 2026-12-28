using Frappe.Platform.Primitives;

namespace Frappe.Platform.Http.Tests;

public sealed class RequestValidatorTests
{
    private static readonly Error Wrong = Error.Validation("platform.line.wrong", "It is wrong.");
    private static readonly string[] One = ["a"];
    private static readonly string[] Two = ["a", "b"];

    [Test]
    public async Task Mistakes_AreToldTogether_EachByItsPath()
    {
        RequestValidator validator = new();
        validator.Field("name", Result.Failure<string>(Wrong));
        validator.Each("lines", Two, (_, line) => line.Field("quantity", Result.Failure<string>(Wrong)));

        var refused = validator.Build(() => "never");

        await Assert
            .That(refused.Error.FieldErrors.Select(error => error.Field))
            .IsEquivalentTo(["name", "lines[0].quantity", "lines[1].quantity"]);
    }

    [Test]
    public async Task ListOfValues_IsReadEachByItsPlace_AndOneThatIsMissingIsAMistake()
    {
        RequestValidator validator = new();

        var read = validator.Values("codes", Two, code => Result.Of(code + code));
        validator.Values("codes", Two, code => code is "b" ? Wrong : Result.Of(code));
        validator.Values<string, string>("missing", values: null, Result.Of);

        await Assert.That(string.Join(',', read)).IsEqualTo("aa,bb");
        await Assert
            .That(validator.Build(() => "never").Error.FieldErrors.Select(error => error.Field))
            .IsEquivalentTo(["codes[1]", "missing"]);
    }

    [Test]
    public async Task IdThatDidNotCome_IsAMistake_AndNotOneThatIsNotFound()
    {
        RequestValidator validator = new();
        var id = Guid.CreateVersion7();

        var read = validator.Id("personId", id);
        validator.Id("pictureId", Guid.Empty);

        await Assert.That(read).IsEqualTo(id);
        await Assert
            .That(validator.Build(() => "never").Error.FieldErrors.Select(error => $"{error.Field} {error.Code}"))
            .IsEquivalentTo(["pictureId platform.request.field_required"]);
    }

    [Test]
    public async Task BodyThatIsAllMistakes_IsAnsweredWithTheFirstOnes()
    {
        RequestValidator validator = new();
        var looked = 0;
        validator.Each("lines", new string?[100_000], (_, _) => looked++);
        validator.Each("others", One, (_, line) =>
        {
            looked++;
            return line.Field("quantity", Result.Failure<string>(Wrong));
        });
        validator.Field("name", Result.Failure<string>(Wrong));

        var refused = validator.Build(() => "never");

        await Assert.That(refused.Error.FieldErrors.Count).IsEqualTo(RequestValidator.MaxErrors);
        await Assert.That(looked).IsEqualTo(0);
    }
}
