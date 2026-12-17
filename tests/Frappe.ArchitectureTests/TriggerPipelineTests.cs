using Frappe.Platform.Triggers;

namespace Frappe.ArchitectureTests;

public sealed class TriggerPipelineTests
{
    [Test]
    public async Task PipelineOrder_Always_DeclaresEveryStepExactlyOnce()
    {
        var declared = TriggerPipelineOrder.Steps;

        await Assert.That(declared.Distinct().Count()).IsEqualTo(declared.Count);
        await Assert.That(declared.Count).IsEqualTo(Enum.GetValues<TriggerStep>().Length);
    }

    [Test]
    public async Task PipelineOrder_Always_OpensTheUnitOfWorkBeforeAuthorizingAndCommitsAfterTheHandler()
    {
        var order = TriggerPipelineOrder.Steps.ToList();

        int At(TriggerStep step) => order.IndexOf(step);

        await Assert.That(At(TriggerStep.ExecutionStrategy)).IsLessThan(At(TriggerStep.UnitOfWorkOpen));
        await Assert.That(At(TriggerStep.UnitOfWorkOpen)).IsLessThan(At(TriggerStep.Authorization));
        await Assert.That(At(TriggerStep.Authorization)).IsLessThan(At(TriggerStep.Handler));
        await Assert.That(At(TriggerStep.Handler)).IsLessThan(At(TriggerStep.Commit));
        await Assert.That(At(TriggerStep.Commit)).IsLessThan(At(TriggerStep.PostCommit));
    }
}
