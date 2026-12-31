using System.Diagnostics;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Http.Tests;

public sealed class ErrorProblemsTests
{
    private const string Code = "platform.sample.not_open";

    [Test]
    [Arguments(ErrorKind.Validation, 400)]
    [Arguments(ErrorKind.NotFound, 404)]
    [Arguments(ErrorKind.Conflict, 409)]
    [Arguments(ErrorKind.BusinessRule, 422)]
    [Arguments(ErrorKind.Unavailable, 503)]
    [Arguments(ErrorKind.TooSoon, 429)]
    [Arguments(ErrorKind.Forbidden, 403)]
    public async Task EveryErrorKind_HasOneStatus(ErrorKind kind, int status)
    {
        await Assert.That(ErrorProblems.StatusOf(kind)).IsEqualTo(status);
    }

    [Test]
    public async Task EveryErrorKind_IsMapped()
    {
        foreach (var kind in Enum.GetValues<ErrorKind>())
        {
            await Assert.That(ErrorProblems.StatusOf(kind)).IsGreaterThanOrEqualTo(400);
            await Assert.That(ProblemTitles.Of(code: null, ErrorProblems.StatusOf(kind), locale: null)).IsNotEmpty();
        }
    }

    [Test]
    public async Task Error_BecomesAProblem_WithItsCodeAsTypeAndMember()
    {
        var problem = Error.Conflict(Code, "Sample 7 is not open.").ToProblem();

        await Assert.That(problem.Type).IsEqualTo("urn:frappe:error:platform.sample.not_open");
        await Assert.That(problem.Title).IsEqualTo("This clashes with something that is already there");
        await Assert.That(problem.Status).IsEqualTo(409);
        await Assert.That(problem.Detail).IsEqualTo("Sample 7 is not open.");
        await Assert.That(problem.Extensions[ErrorProblems.CodeMember]).IsEqualTo(Code);
        await Assert.That(problem.Extensions.ContainsKey(ErrorProblems.ErrorsMember)).IsFalse();
    }

    /// <summary>A handler may find more than a request may tell.</summary>
    [Test]
    public async Task Problem_TellsAsManyMistakesAsAPersonCorrects()
    {
        var error = Error.Validation([
            .. Enumerable.Range(0, 500).Select(index => new FieldError($"codes[{index}]", Code, "It is not one.")),
        ]);

        var told = (FieldProblem[])error.ToProblem().Extensions[ErrorProblems.ErrorsMember]!;

        await Assert.That(told).Count().IsEqualTo(RequestValidator.MaxErrors);
        await Assert.That(told[^1].Field).IsEqualTo("codes[99]");
    }

    [Test]
    [Arguments(400)]
    [Arguments(401)]
    [Arguments(403)]
    [Arguments(404)]
    [Arguments(405)]
    [Arguments(412)]
    [Arguments(413)]
    [Arguments(415)]
    [Arguments(428)]
    [Arguments(429)]
    [Arguments(500)]
    [Arguments(503)]
    public async Task ProblemOfAStatus_AlwaysCarriesADetail_OfItsOwn(int status)
    {
        var problem = ErrorProblems.OfStatus(status);

        await Assert.That(problem.Detail).IsNotEmpty();
        await Assert.That(problem.Detail).IsEqualTo(ErrorProblems.DetailOf(status));
        await Assert.That(problem.Detail).IsNotEqualTo(ErrorProblems.DetailOf(418));
    }

    /// <summary>
    /// Some endpoints change a part that has a version of its own, and an ETag says the one of the whole.
    /// </summary>
    [Test]
    public async Task MissingIfMatch_IsAskedForAsAVersion_AndNotOnlyAsAnETag() =>
        await Assert.That(ErrorProblems.DetailOf(428)).Contains("version of the part").And.Contains("ETag");

    [Test]
    public async Task Problem_KeepsTheDetailItWasGiven()
    {
        var problem = ErrorProblems.Problem(429, ErrorProblems.RateLimitedCode, "Thirty a minute.");

        await Assert.That(problem.Detail).IsEqualTo("Thirty a minute.");
    }

    [Test]
    public async Task Problem_CarriesTheCurrentTrace()
    {
        using var activity = new Activity("request");
        activity.Start();

        var problem = Error.NotFound(Code, "Not here.").ToProblem();

        await Assert.That(problem.Extensions[ErrorProblems.TraceIdMember]).IsEqualTo(activity.TraceId.ToHexString());
    }

    [Test]
    public async Task ValidationError_ListsEveryFieldError_WithItsPathCodeAndDetail()
    {
        var error = Error.Validation([
            new FieldError("name", "platform.name.empty", "A name is required."),
            new FieldError("parts[0].quantity", "platform.quantity.negative", "Must be positive."),
            new FieldError("name", "platform.name.too_long", "At most 80 characters."),
        ]);

        var problem = error.ToProblem();

        var errors = (FieldProblem[])problem.Extensions[ErrorProblems.ErrorsMember]!;
        await Assert.That(problem.Status).IsEqualTo(400);
        await Assert
            .That(errors)
            .IsEquivalentTo([
                FieldProblem.Of("name", "platform.name.empty", "A name is required."),
                FieldProblem.Of("parts[0].quantity", "platform.quantity.negative", "Must be positive."),
                FieldProblem.Of("name", "platform.name.too_long", "At most 80 characters."),
            ]);
    }

    [Test]
    [Arguments(404, "platform.request.not_found")]
    [Arguments(405, "platform.request.method_not_allowed")]
    [Arguments(429, "platform.request.rate_limited")]
    [Arguments(500, "platform.unexpected")]
    [Arguments(502, "platform.unexpected")]
    [Arguments(400, "platform.request.invalid")]
    public async Task ProblemNoHandlerProduced_GetsACodeFromItsStatus(int status, string code)
    {
        await Assert.That(ErrorProblems.CodeOf(status)).IsEqualTo(code);
    }
}
