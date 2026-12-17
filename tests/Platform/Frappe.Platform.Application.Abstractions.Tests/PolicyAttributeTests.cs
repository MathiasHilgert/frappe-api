using System.Reflection;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using TUnit.Assertions.Enums;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class PolicyAttributeTests
{
    [Test]
    public async Task PolicyKinds_Always_AreTheClosedSetOfFive()
    {
        var kinds = typeof(PolicyAttribute)
            .Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(PolicyAttribute)))
            .Select(type => type.Name);

        await Assert
            .That(kinds)
            .IsEquivalentTo(
                [
                    nameof(PermissionAttribute),
                    nameof(SelfAttribute),
                    nameof(PublicAttribute),
                    nameof(SystemAttribute),
                    nameof(WebhookAttribute),
                ],
                CollectionOrdering.Any
            );
    }

    [Test]
    public async Task PolicyAttribute_Always_CannotBeDerivedOutsideItsAssembly()
    {
        var constructors = typeof(PolicyAttribute).GetConstructors(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
        );

        await Assert.That(constructors.All(constructor => constructor.IsFamilyAndAssembly)).IsTrue();
    }

    [Test]
    public async Task Permission_OnCommand_ExposesItsHandWrittenName()
    {
        var policy = typeof(SampleMessages.RenameSample).GetCustomAttribute<PolicyAttribute>();

        var permission = policy as PermissionAttribute;

        await Assert.That(permission?.Name).IsEqualTo("platform.sample.rename");
    }

    [Test]
    public async Task System_OnQuery_ResolvesToTheSystemPolicy()
    {
        var policy = typeof(SampleMessages.GetSampleSummary).GetCustomAttribute<PolicyAttribute>();

        var isSystem = policy is SystemAttribute;

        await Assert.That(isSystem).IsTrue();
    }

    [Test]
    public async Task Self_OnQuery_NamesTheSubjectProperty()
    {
        var policy = typeof(SampleMessages.GetMySamples).GetCustomAttribute<PolicyAttribute>();

        var self = policy as SelfAttribute;

        await Assert.That(self?.Property).IsEqualTo("UserId");
    }

    [Test]
    public async Task Slo_OnCommand_CarriesItsObjectives()
    {
        var slo = typeof(SampleMessages.RenameSample).GetCustomAttribute<SloAttribute>();

        var objectives = (slo?.Availability, slo?.LatencyP95Ms);

        await Assert.That(objectives).IsEqualTo((99.9, 300));
    }

    [Test]
    public async Task Handler_ForCommand_ReturnsTheDeclaredResultType()
    {
        var handler = new SampleMessages.RenameSampleHandler();

        var name = LocalizedText.FromStorage(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = "new" });

        var result = await handler.Handle(new SampleMessages.RenameSample(name), CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
    }
}
