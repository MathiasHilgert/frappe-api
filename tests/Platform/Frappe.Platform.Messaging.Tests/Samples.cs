using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Contracts;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Messaging.Tests;

#pragma warning disable MA0048, SA1402, SA1649 // The sample messages, publishers and subscribers of these tests live together.

[Event("gadgets.gadget.built")]
internal sealed record GadgetBuiltV1(Guid GadgetId) : IIntegrationEvent;

[Event("gadgets.catalogue.changed", IsGlobal = true)]
internal sealed record GadgetCatalogueChangedV1(Guid GadgetId) : IIntegrationEvent;

[Event("gadgets.gadget.built")]
internal sealed record GadgetBuiltRenamedV1(Guid GadgetId) : IIntegrationEvent;

[Event("gadgets.gadget.built")]
internal sealed record GadgetBuiltV2(Guid GadgetId, string Currency) : IIntegrationEvent;

[Command("probes.probe.calibrate")]
internal sealed record CalibrateProbeV1(Guid ProbeId) : IIntegrationCommand;

[Event("gadgets.gadget.closed")]
internal sealed record GadgetClosed(Guid GadgetId) : IIntegrationEvent;

[Event("Gadgets.Closed")]
internal sealed record BadlyNamedV1(Guid GadgetId) : IIntegrationEvent;

[Event("gadgets.gadget.shipped")]
internal sealed record NotAnEventV1(Guid GadgetId);

[InternalMessage("greet", IsGlobal = true)]
internal sealed record GreetVisitor : IInternalMessage;

internal sealed class GreetVisitorSubscriber : ISubscriber<GreetVisitor>
{
    public ValueTask<Result> Handle(IncomingMessage<GreetVisitor> incoming, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Success);
}

[InternalMessage("reconcile")]
internal sealed record ReconcileGadgets : IInternalMessage;

internal sealed record GadgetBuilt(Guid GadgetId) : IDomainEvent;

internal static class SampleErrors
{
    public const string AlreadyCalibratedCode = "probes.probe.already_calibrated";
    public const string NotFoundCode = "probes.probe.not_found";
    public const string DeclinedCode = "probes.probe.declined";
}

[Permission("probes.probe.calibrate")]
internal sealed record CalibrateProbe(ProbeId ProbeId) : ICommand<Result>;

internal sealed class CalibrateProbeHandler : ICommandHandler<CalibrateProbe, Result>
{
    public ValueTask<Result> Handle(CalibrateProbe command, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Success);
}

[AlreadyHandled(SampleErrors.AlreadyCalibratedCode)]
[RetryOn(SampleErrors.NotFoundCode)]
internal sealed class CalibrateProbeSubscriber(ICommandHandler<CalibrateProbe, Result> handler)
    : ISubscriber<CalibrateProbeV1>
{
    public ValueTask<Result> Handle(IncomingMessage<CalibrateProbeV1> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new ProbeId(incoming.Payload.ProbeId)), cancellationToken);
}

internal sealed class SecondCalibrationSubscriber : ISubscriber<CalibrateProbeV1>
{
    public ValueTask<Result> Handle(IncomingMessage<CalibrateProbeV1> incoming, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Success);
}

[LatestStateOnly]
internal sealed class GadgetBuiltSubscriber : ISubscriber<GadgetBuiltV1>
{
    public ValueTask<Result> Handle(IncomingMessage<GadgetBuiltV1> incoming, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Success);
}

internal sealed class GadgetBuiltPublisher : IPublisher<GadgetBuilt, GadgetBuiltV1>
{
    public GadgetBuiltV1 Map(GadgetBuilt domainEvent) => new(domainEvent.GadgetId);
}

internal sealed class CommandPublisher : IPublisher<GadgetBuilt, CalibrateProbeV1>
{
    public CalibrateProbeV1 Map(GadgetBuilt domainEvent) => new(domainEvent.GadgetId);
}

internal sealed class GadgetCatalogueChangedPublisher : IPublisher<GadgetBuilt, GadgetCatalogueChangedV1>
{
    public GadgetCatalogueChangedV1 Map(GadgetBuilt domainEvent) => new(domainEvent.GadgetId);
}
