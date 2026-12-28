using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Types;

public sealed class BusinessTypeTests
{
    [Test]
    public async Task TypeThatLeavesTheFile_IsRetired_AndOneThatComesBackIsOffered()
    {
        var type = BusinessType.List(BusinessBuilder.Type("bar"), Text("Bar"), Text("Drinks."), position: 1);
        type.Retire();
        var wasRetired = type.IsRetired;

        type.Describe(Text("Pub"), Text("More drinks."), position: 4);

        await Assert.That(wasRetired).IsTrue();
        await Assert.That(type.IsRetired).IsFalse();
        await Assert.That(type.Name.In("en")).IsEqualTo("Pub");
        await Assert.That(type.Description.In("en")).IsEqualTo("More drinks.");
        await Assert.That(type.Position).IsEqualTo(4);
    }

    private static LocalizedText Text(string english) =>
        LocalizedText.Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = english }).Value;
}
