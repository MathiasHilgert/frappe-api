using System.Collections.Frozen;
using System.Diagnostics.Metrics;
using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application;

/// <summary>The module's own metrics, and the alerts on them.</summary>
// People keep registering without it: the alert says that leaked passwords are being accepted. One call that takes
// too long is not an outage, so it has to fail in both halves of the hour and never answer. What is counted
// on a counter that did not exist counts too; one that nobody read for a while did exist.
[Alert(
    "FrappeIdentityLeakCheckDown",
    "The service of leaked passwords has not answered for an hour: passwords are accepted unchecked.",
    Expression = $"{UnansweredLately} and {UnansweredBefore} unless {AnsweredLately}"
)]
// One person who forgets is a few. Three wrong for each right one, and many, is somebody trying lists of passwords.
// Whoever is signed in and proves it again counts on both sides.
[Alert(
    "FrappeIdentitySignInFailuresRise",
    "Most sign-ins fail: somebody may be trying passwords.",
    Expression = """
        sum(increase(frappe_identity_sign_ins_total{frappe_identity_sign_in_outcome=~"Rejected|Limited"}[15m])) > 100
        and sum(increase(frappe_identity_sign_ins_total{frappe_identity_sign_in_outcome=~"Rejected|Limited"}[15m]))
          > 3 * (sum(increase(frappe_identity_sign_ins_total{frappe_identity_sign_in_outcome=~"Opened|Proven"}[15m])) or vector(0))
        """
)]
// People ask for a code and use it within minutes. When many ask and nearly nobody does, the mails are not arriving, or
// somebody asks for codes with addresses that are not theirs.
[Alert(
    "FrappeIdentityCodesUnused",
    "Nearly nobody uses the codes they ask for: the mails do not arrive, or somebody asks with addresses of others.",
    Expression = """
        sum(increase(frappe_identity_codes_total{frappe_identity_code_outcome="Asked"}[1h] offset 15m)) > 20
        and sum(increase(frappe_identity_codes_total{frappe_identity_code_outcome="Asked"}[1h] offset 15m))
          > 10 * (sum(increase(frappe_identity_codes_total{frappe_identity_code_outcome="Accepted"}[75m])) or vector(0))
        """,
    For = "15m"
)]
internal static class IdentityTelemetry
{
    public const string MeterName = "Frappe.Identity";

    private const string Unanswered =
        "frappe_identity_leak_checks_total{frappe_identity_leak_check_answered=\"false\"}";

    private const string Answered = "frappe_identity_leak_checks_total{frappe_identity_leak_check_answered=\"true\"}";

    // What each grew since its last value before the window, and all of it when it had none: one that nobody read for a while
    // is not new.
    private const string UnansweredLately =
        $"sum((last_over_time({Unanswered}[30m]) and (resets({Unanswered}[7d]) > resets({Unanswered}[10050m] offset 30m))) or "
        + $"(last_over_time({Unanswered}[30m]) - last_over_time({Unanswered}[7d] offset 30m) >= 0) or last_over_time({Unanswered}[30m])) > 0";

    private const string UnansweredBefore =
        $"sum((last_over_time({Unanswered}[30m] offset 30m) and (resets({Unanswered}[7d] offset 30m) > resets({Unanswered}[10050m] offset 1h))) or "
        + $"(last_over_time({Unanswered}[30m] offset 30m) - last_over_time({Unanswered}[7d] offset 1h) >= 0) or last_over_time({Unanswered}[30m] offset 30m)) > 0";

    private const string AnsweredLately =
        $"sum((last_over_time({Answered}[1h]) and (resets({Answered}[7d]) > resets({Answered}[10020m] offset 1h))) or "
        + $"(last_over_time({Answered}[1h]) - last_over_time({Answered}[7d] offset 1h) >= 0) or last_over_time({Answered}[1h])) > 0";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> CodeCount = Meter.CreateCounter<long>(
        "frappe.identity.codes",
        description: "Codes sent by mail, by purpose and by what happened with them."
    );

    private static readonly Counter<long> LeakChecks = Meter.CreateCounter<long>(
        "frappe.identity.leak_checks",
        description: "Passwords looked up in the known leaks, by whether the service answered."
    );

    private static readonly Counter<long> SignIns = Meter.CreateCounter<long>(
        "frappe.identity.sign_ins",
        description: "Sign-ins, by method and by how they ended."
    );

    private static readonly Counter<long> Tokens = Meter.CreateCounter<long>(
        "frappe.identity.tokens",
        description: "Session tokens that came with a request, by whether they are good."
    );

    private static readonly FrozenSet<string> RefusalsOfACode = FrozenSet.Create(
        StringComparer.Ordinal,
        CodeErrors.RejectedCode,
        CodeErrors.ExpiredCode,
        CodeErrors.SpentCode,
        CodeErrors.TooManyCode,
        RegistrationErrors.NotFoundCode,
        PasswordResetErrors.NotFoundCode,
        EmailChangeErrors.NotFoundCode
    );

    public static void TokenRead(bool good) =>
        Tokens.Add(1, new KeyValuePair<string, object?>("frappe.identity.token.good", good));

    public static void SignedIn(SignInMethod method, SignInOutcome outcome) =>
        SignIns.Add(
            1,
            new("frappe.identity.sign_in.method", method.ToString()),
            new("frappe.identity.sign_in.outcome", outcome.ToString())
        );

    public static void Code(CodePurpose purpose, CodeOutcome outcome) =>
        CodeCount.Add(
            1,
            new("frappe.identity.code.purpose", purpose.ToString()),
            new("frappe.identity.code.outcome", outcome.ToString())
        );

    /// <summary>
    /// Counts a password that was checked. Only a wrong one is rejected, because an alert takes those for somebody trying
    /// passwords. A session that ended meanwhile, or a write that failed, says nothing of the password: the metric of
    /// its trigger has it, with its error.
    /// </summary>
    /// <param name="result">How the request ended.</param>
    /// <param name="right">What the right password gave.</param>
    public static void PasswordTried(IOutcome result, SignInOutcome right)
    {
        if (result.IsSuccess)
            SignedIn(SignInMethod.Password, right);
        else if (string.Equals(result.Error.Code, SessionErrors.RejectedCode, StringComparison.Ordinal))
            SignedIn(SignInMethod.Password, SignInOutcome.Rejected);
    }

    /// <summary>
    /// Counts a code that was typed. It is refused when it is wrong, no longer good, of nothing that exists, or of an
    /// address with too many wrong ones, and whenever whoever typed it is told so. Any other failure says nothing of the
    /// code, as with a password.
    /// </summary>
    public static void CodeTried(CodePurpose purpose, IOutcome result)
    {
        if (result.IsSuccess)
            Code(purpose, CodeOutcome.Accepted);
        else if (RefusalsOfACode.Contains(result.Error.Code))
            Code(purpose, CodeOutcome.Refused);
    }

    public static void LeakChecked(bool answered) =>
        LeakChecks.Add(1, new KeyValuePair<string, object?>("frappe.identity.leak_check.answered", answered));
}
