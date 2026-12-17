namespace Frappe.Platform.Messaging.Tests;

public sealed class MessageDescriptorTests
{
    [Test]
    public async Task Event_TakesItsSubjectFromTheHandWrittenNameAndTheVersionSuffix()
    {
        var descriptor = MessageDescriptor.Of(typeof(GadgetBuiltV1));

        await Assert.That(descriptor.Subject).IsEqualTo("frappe.gadgets.gadget.built.v1");
        await Assert.That(descriptor.Kind).IsEqualTo(MessageKind.Event);
        await Assert.That(descriptor.Module).IsEqualTo("gadgets");
    }

    [Test]
    public async Task RenamingTheType_DoesNotChangeTheContract()
    {
        var renamed = MessageDescriptor.Of(typeof(GadgetBuiltRenamedV1));

        await Assert.That(renamed.Subject).IsEqualTo(MessageDescriptor.Of(typeof(GadgetBuiltV1)).Subject);
    }

    [Test]
    public async Task NewVersion_IsANewSubject()
    {
        var descriptor = MessageDescriptor.Of(typeof(GadgetBuiltV2));

        await Assert.That(descriptor.Subject).IsEqualTo("frappe.gadgets.gadget.built.v2");
    }

    [Test]
    public async Task Command_BelongsToTheModuleThatReceivesIt()
    {
        var descriptor = MessageDescriptor.Of(typeof(CalibrateProbeV1));

        await Assert.That(descriptor.Subject).IsEqualTo("frappe.probes.probe.calibrate.v1");
        await Assert.That(descriptor.Kind).IsEqualTo(MessageKind.Command);
        await Assert.That(descriptor.Module).IsEqualTo("probes");
    }

    [Test]
    [Arguments(typeof(GadgetClosed))]
    [Arguments(typeof(BadlyNamedV1))]
    [Arguments(typeof(NotAnEventV1))]
    [Arguments(typeof(ReconcileGadgets))]
    [Arguments(typeof(string))]
    public async Task TypeThatDeclaresNoValidContract_IsRejected(Type type)
    {
        // No version suffix; a name outside the grammar; no marker interface; a private message outside a module.
        var act = () => MessageDescriptor.Of(type);

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Event_IsGlobal_OnlyWhenItsContractSaysSo()
    {
        await Assert.That(MessageDescriptor.Of(typeof(GadgetCatalogueChangedV1)).IsGlobal).IsTrue();
        await Assert.That(MessageDescriptor.Of(typeof(GadgetBuiltV1)).IsGlobal).IsFalse();
        await Assert.That(MessageDescriptor.Of(typeof(CalibrateProbeV1)).IsGlobal).IsFalse();
    }
}
