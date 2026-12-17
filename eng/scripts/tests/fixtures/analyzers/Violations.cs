// One deliberate violation per in-house analyzer that applies to Application (SubscriberViolations.cs holds the rest). The runner builds this file in a scratch module and expects
// every FRAPPE diagnostic below; nothing here is ever part of the solution.
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Sample.Application;

// FRAPPE1001: a message with no policy.
internal sealed record NoPolicy : ICommand<Result>;

// FRAPPE1002: a name that does not follow the grammar.
[Permission("Sample.Bad-Name")]
internal sealed record BadGrammar : ICommand<Result>;

// FRAPPE1003: a name that belongs to another module.
[Permission("orders.order.place")]
internal sealed record WrongModule : ICommand<Result>;

// FRAPPE1004: a metric label with unbounded values.
[Metric("sample.thing.counted", Labels = [nameof(TenantId)])]
internal sealed record ThingCounted(Guid TenantId) : IDomainEvent;

internal interface IGateway
{
    [SideEffect]
    Result Charge();
}

internal sealed class Caller(IGateway gateway)
{
    // FRAPPE1005: a discarded result. FRAPPE1006: a side effect outside an [ExternalEffect] handler.
    public void Run() => gateway.Charge();
}
