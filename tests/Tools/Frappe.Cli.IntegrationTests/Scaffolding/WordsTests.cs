using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

public sealed class WordsTests
{
    [Test]
    [Arguments("Order", "Orders")]
    [Arguments("Category", "Categories")]
    [Arguments("Delivery", "Deliveries")]
    [Arguments("Day", "Days")]
    [Arguments("Dish", "Dishes")]
    [Arguments("Box", "Boxes")]
    public async Task Plural_FollowsTheNoun(string noun, string plural) =>
        await Assert.That(Words.Plural(noun)).IsEqualTo(plural);

    [Test]
    [Arguments("Place", "Placed")]
    [Arguments("Open", "Opened")]
    [Arguments("Cancel", "Cancelled")]
    [Arguments("Ship", "Shipped")]
    [Arguments("Apply", "Applied")]
    [Arguments("Delay", "Delayed")]
    [Arguments("Pay", "Paid")]
    [Arguments("Send", "Sent")]
    public async Task Participle_NamesWhatHappened(string verb, string participle) =>
        await Assert.That(Words.Participle(verb)).IsEqualTo(participle);

    [Test]
    [Arguments("OpenOrderLine", "open_order_line", "open-order-line")]
    [Arguments("Order", "order", "order")]
    public async Task Name_IsSnakeOnTheWire_AndKebabInARoute(string name, string snake, string kebab)
    {
        await Assert.That(Words.Snake(name)).IsEqualTo(snake);
        await Assert.That(Words.Kebab(name)).IsEqualTo(kebab);
    }

    [Test]
    [Arguments("order")]
    [Arguments("Order_Line")]
    [Arguments("../Order")]
    [Arguments("Order Line")]
    [Arguments("")]
    public async Task NameThatIsNotPascal_IsRefused(string name) => await Assert.That(Words.IsPascal(name)).IsFalse();
}
