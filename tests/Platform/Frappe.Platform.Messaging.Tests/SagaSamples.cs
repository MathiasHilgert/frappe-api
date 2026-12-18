using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Messaging.Tests;

#pragma warning disable MA0048, SA1402, SA1649 // The sample sagas of these tests live together.

internal sealed class GadgetState : SagaState
{
    public Guid GadgetId { get; set; }

    public Guid OtherId { get; set; }
}

internal sealed class GadgetSaga : Saga<GadgetState>, IStartedBy<GadgetBuiltV1>
{
    public ValueTask<Result> Handle(GadgetBuiltV1 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by) =>
        by.Message<GadgetBuiltV1>(message => message.GadgetId).ToState(state => state.GadgetId);
}

internal sealed class RivalSaga : Saga<GadgetState>, IStartedBy<GadgetBuiltV1>
{
    public ValueTask<Result> Handle(GadgetBuiltV1 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by) =>
        by.Message<GadgetBuiltV1>(message => message.GadgetId).ToState(state => state.GadgetId);
}

internal sealed class NeverStartedSaga : Saga<GadgetState>, IHandles<GadgetBuiltV1>
{
    public ValueTask<Result> Handle(GadgetBuiltV1 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by) =>
        by.Message<GadgetBuiltV1>(message => message.GadgetId).ToState(state => state.GadgetId);
}

internal sealed class TwiceStartedSaga : Saga<GadgetState>, IStartedBy<GadgetBuiltV1>, IStartedBy<GadgetBuiltV2>
{
    public ValueTask<Result> Handle(GadgetBuiltV1 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    public ValueTask<Result> Handle(GadgetBuiltV2 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by)
    {
        by.Message<GadgetBuiltV1>(message => message.GadgetId).ToState(state => state.GadgetId);
        by.Message<GadgetBuiltV2>(message => message.GadgetId).ToState(state => state.GadgetId);
    }
}

internal sealed class UncorrelatedSaga : Saga<GadgetState>, IStartedBy<GadgetBuiltV1>, IHandles<GadgetBuiltV2>
{
    public ValueTask<Result> Handle(GadgetBuiltV1 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    public ValueTask<Result> Handle(GadgetBuiltV2 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by) =>
        by.Message<GadgetBuiltV1>(message => message.GadgetId).ToState(state => state.GadgetId);
}

internal sealed class TwoKeysSaga : Saga<GadgetState>, IStartedBy<GadgetBuiltV1>, IHandles<GadgetBuiltV2>
{
    public ValueTask<Result> Handle(GadgetBuiltV1 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    public ValueTask<Result> Handle(GadgetBuiltV2 message, SagaContext context, CancellationToken cancellationToken)
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by)
    {
        by.Message<GadgetBuiltV1>(message => message.GadgetId).ToState(state => state.GadgetId);
        by.Message<GadgetBuiltV2>(message => message.GadgetId).ToState(state => state.OtherId);
    }
}

internal sealed class CatalogueSaga : Saga<GadgetState>, IStartedBy<GadgetCatalogueChangedV1>
{
    public ValueTask<Result> Handle(
        GadgetCatalogueChangedV1 message,
        SagaContext context,
        CancellationToken cancellationToken
    )
    {
        context.Complete();
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<GadgetState> by) =>
        by.Message<GadgetCatalogueChangedV1>(message => message.GadgetId).ToState(state => state.GadgetId);
}
