using ArchUnitNET.TUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Frappe.ArchitectureTests;

public sealed class VisibilityTests
{
    [Test]
    public void ConcreteBuildingBlockClasses_Always_AreSealedOrAbstract()
    {
        var rule = Classes().That().AreNotAbstract().Should().BeSealed();

        rule.Check(PlatformAssemblies.Architecture);
    }
}
