using Frappe.Identity.Application;
using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Identity.UnitTests;

/// <summary>Which failures say that a password or a code was wrong, and which say nothing of it.</summary>
public sealed class OutcomeTests
{
    [Test]
    public async Task Code_IsRefusedWhenItIsWrongOrNoLongerGoodOrOfNothing()
    {
        Error[] refusals =
        [
            CodeErrors.Rejected,
            CodeErrors.Expired,
            CodeErrors.Spent,
            CodeErrors.TooManyFailures(TimeSpan.FromMinutes(1)),
            RegistrationErrors.NotFound,
            PasswordResetErrors.NotFound,
            EmailChangeErrors.NotFound,
        ];
        using MetricRecorder codes = new("frappe.identity.codes");

        foreach (var refusal in refusals)
            IdentityTelemetry.CodeTried(CodePurpose.EmailChange, Result.Failure(refusal));

        await Assert
            .That(codes.Measurements.Select(one => one.Labels["frappe.identity.code.outcome"]))
            .IsEquivalentTo(Enumerable.Repeat("Refused", refusals.Length));
    }

    [Test]
    public async Task FailureThatSaysNothingOfTheCodeOrThePassword_IsNotMeasured()
    {
        Error[] others = [SessionErrors.NotFound, AccountErrors.NotFound, SubjectErrors.EmailTaken];
        using MetricRecorder codes = new("frappe.identity.codes");

        foreach (var other in others)
            IdentityTelemetry.CodeTried(CodePurpose.EmailChange, Result.Failure(other));

        await Assert.That(codes.Measurements).IsEmpty();

        using MetricRecorder signIns = new("frappe.identity.sign_ins");
        foreach (var other in others)
            IdentityTelemetry.PasswordTried(Result.Failure(other), SignInOutcome.Proven);

        await Assert.That(signIns.Measurements).IsEmpty();
    }
}
