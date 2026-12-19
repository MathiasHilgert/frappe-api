using Frappe.Geo.Domain.Holidays;
using static Frappe.Geo.UnitTests.Holidays.HolidayFixtures;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class HolidayCategoryTests
{
    [Test]
    public async Task Category_IsListed_Described_AndRetired()
    {
        var category = HolidayCategory.List(Country, "tourism", Text("Tourism"), isDayOff: true);

        await Assert.That(category.Country).IsEqualTo(Country);
        await Assert.That(category.Code).IsEqualTo("tourism");
        await Assert.That(category.IsDayOff).IsTrue();
        await Assert.That(category.IsRetired).IsFalse();

        category.Describe(Text("Tourist bridge"), isDayOff: false);
        category.Retire();

        await Assert.That(category.Name).IsEqualTo(Text("Tourist bridge"));
        await Assert.That(category.IsDayOff).IsFalse();
        await Assert.That(category.IsRetired).IsTrue();
    }

    [Test]
    public async Task Book_TellsTheCategoriesAnOfficialFileSpeaksFor()
    {
        var book = Book();

        await Assert.That(book.IsOfficial("holiday")).IsTrue();
        await Assert.That(book.IsOfficial("tourism")).IsTrue();
        await Assert.That(book.IsOfficial("commercial")).IsFalse();
    }
}
