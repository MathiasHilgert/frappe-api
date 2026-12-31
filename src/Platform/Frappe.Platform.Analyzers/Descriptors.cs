using Microsoft.CodeAnalysis;

namespace Frappe.Platform.Analyzers;

internal static class Descriptors
{
    public static readonly DiagnosticDescriptor PolicyCount = Create(
        "FRAPPE1001",
        "A command or query declares exactly one authorization policy",
        "'{0}' declares {1} authorization policies; a command or query declares exactly one"
    );

    public static readonly DiagnosticDescriptor ContractNameGrammar = Create(
        "FRAPPE1002",
        "A contract name follows the module.entity.name grammar",
        "'{0}' is not a valid {1}: expected three lower-case snake_case segments, 'module.entity.name', written as a constant"
    );

    public static readonly DiagnosticDescriptor ContractNameModule = Create(
        "FRAPPE1003",
        "A contract name starts with its declaring module",
        "The {1} '{0}' must start with the declaring module '{2}'"
    );

    public static readonly DiagnosticDescriptor UnboundedMetricLabel = Create(
        "FRAPPE1004",
        "A metric label has a bounded set of values",
        "Metric label '{0}' {1}"
    );

    public static readonly DiagnosticDescriptor DiscardedResult = Create(
        "FRAPPE1005",
        "A Result is never discarded",
        "The Result of this expression is discarded; return it or branch on it"
    );

    public static readonly DiagnosticDescriptor SideEffectInUnitOfWork = Create(
        "FRAPPE1006",
        "An external side effect never runs inside a unit of work",
        "'{0}' has an external side effect and can only be called from a type marked [ExternalEffect]"
    );

    public static readonly DiagnosticDescriptor UnknownErrorCode = Create(
        "FRAPPE1007",
        "A subscriber's error code override names an error code constant",
        "[{0}] takes a reference to an error code constant (a const whose name ends in 'Code'), so that the code exists"
    );

    public static readonly DiagnosticDescriptor SagaWaitsForever = Create(
        "FRAPPE1008",
        "Every wait of a saga has a timeout",
        "After '{0}' the saga waits with no timeout; request one or complete the saga"
    );

    public static readonly DiagnosticDescriptor UnhandledTimeout = Create(
        "FRAPPE1009",
        "A saga handles every timeout it requests",
        "'{0}' requests the timeout '{1}' and does not implement IHandlesTimeout<{1}>"
    );

    public static readonly DiagnosticDescriptor SystemMessageOverHttp = Create(
        "FRAPPE1010",
        "An endpoint never dispatches a [System] message",
        "'{0}' is [System]: it runs in-process only and an endpoint cannot dispatch it"
    );

    public static readonly DiagnosticDescriptor RawCommandProperty = Create(
        "FRAPPE1011",
        "A command is made of valid values",
        "'{0}.{1}' is a {2}; a command carries value objects, typed ids, enums, booleans and dates"
    );

    public static readonly DiagnosticDescriptor EmptyTypedId = Create(
        "FRAPPE1012",
        "A typed id always identifies something",
        "This '{0}' is empty; create it with New() or from an existing id"
    );

    public static readonly DiagnosticDescriptor FromStorageOutsideInfrastructure = Create(
        "FRAPPE1013",
        "FromStorage is only for values that come from storage",
        "'{0}.FromStorage' skips validation and is only for Infrastructure; use Create"
    );

    public static readonly DiagnosticDescriptor FacadeWithoutData = Create(
        "FRAPPE1014",
        "A facade only reads",
        "'{0}.{1}' must return Result<T>: a facade reads, and a change is an asynchronous command or an event"
    );

    public static readonly DiagnosticDescriptor PersonalValueInMessage = Create(
        "FRAPPE1015",
        "A message never carries personal data",
        "'{0}' is personal data; a message carries the id, and whoever needs the value reads it through a facade"
    );

    public static readonly DiagnosticDescriptor HandlerThrows = Create(
        "FRAPPE1016",
        "A handler returns its failures",
        "A handler returns an expected failure as an Error instead of throwing '{0}'"
    );

    public static readonly DiagnosticDescriptor TrackingQueryService = Create(
        "FRAPPE1017",
        "A query service never tracks",
        "'{0}' is read with change tracking; start the query with AsNoTracking()"
    );

    public static readonly DiagnosticDescriptor StepUpOffTheMessage = Create(
        "FRAPPE1018",
        "[StepUp] goes on the message",
        "[StepUp] on '{0}' does nothing: only the one on the command or the query itself is read"
    );

    public static readonly DiagnosticDescriptor TextInTheLanguageOfTheServer = Create(
        "FRAPPE1019",
        "A text is read in somebody's language",
        "'{0}.{1}' is read in the language of the server; use Texts.Of({0}.ResourceManager, locale).Get(nameof({0}.{1}))"
    );

    public static readonly DiagnosticDescriptor DelicateReadOfNothing = Create(
        "FRAPPE1020",
        "A delicate read says what it showed",
        "'{0}' answers '{1}', which is [Audited], and never says what it showed: call IAuditNote.About, or suppress this with the reason"
    );

    private static DiagnosticDescriptor Create(string id, string title, string message) =>
        new(id, title, message, "Frappe", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
