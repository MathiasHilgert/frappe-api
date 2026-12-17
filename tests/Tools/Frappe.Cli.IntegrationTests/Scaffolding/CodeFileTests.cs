using Frappe.Cli.Scaffolding;

namespace Frappe.Cli.IntegrationTests.Scaffolding;

/// <summary>An edit adds its member and leaves everything the developer wrote as it was.</summary>
public sealed class CodeFileTests
{
    private const string Order = """
        using System;
        using Frappe.Platform.Domain;

        namespace Frappe.Orders.Domain.Orders;

        internal sealed class Order
        {
            public int Total { get; private set; } // counted in cents

            public void Place() { }

            private void Check() { }
        }
        """;

    [Test]
    public async Task Property_GoesAfterTheLastProperty()
    {
        var edited = CodeFile.AddProperty(Order, "Order", "public int Tip { get; }");

        await Assert
            .That(edited)
            .IsEqualTo(
                Order.Replace(
                    "private set; }",
                    "private set; }\n\n    public int Tip { get; }",
                    StringComparison.Ordinal
                )
            );
    }

    [Test]
    public async Task Method_GoesAfterTheLastPublicOne_BeforeThePrivateOnes()
    {
        var edited = CodeFile.AddMethod(Order, "Order", "public void Serve() { }");

        await Assert
            .That(edited)
            .IsEqualTo(
                Order.Replace("Place() { }", "Place() { }\n\n    public void Serve() { }", StringComparison.Ordinal)
            );
    }

    [Test]
    public async Task TypeWithoutABody_GetsOne()
    {
        var edited = CodeFile.AddProperty("class Orders(int x) : Base(x);", "Orders", "public int Y => 1;");

        await Assert.That(edited).IsEqualTo("class Orders(int x) : Base(x)\n{\n    public int Y => 1;\n}");
    }

    [Test]
    public async Task Using_KeepsTheOrder_AndIsAddedOnce()
    {
        var edited = CodeFile.AddUsing(Order, "Frappe.Orders.Contracts");

        await Assert
            .That(edited)
            .StartsWith("using System;\nusing Frappe.Orders.Contracts;\nusing Frappe.Platform.Domain;");
        await Assert.That(CodeFile.AddUsing(edited, "Frappe.Orders.Contracts")).IsEqualTo(edited);
    }

    [Test]
    [Arguments("[]", "[new A()]")]
    [Arguments("[new B()]", "[new B(), new A()]")]
    [Arguments("[new B(),]", "[new B(),new A()]")]
    public async Task Element_IsAddedToTheEndOfTheList(string before, string after)
    {
        var edited = CodeFile.AddElement($"class C {{ static X All {{ get; }} = {before}; }}", "All", "new A()");

        await Assert.That(edited).IsEqualTo($"class C {{ static X All {{ get; }} = {after}; }}");
    }

    [Test]
    public async Task MissingType_IsNamed() =>
        await Assert
            .That(() => CodeFile.AddMethod(Order, "Invoice", "void X();"))
            .Throws<InvalidOperationException>()
            .WithMessage("The type Invoice was not found.", StringComparison.Ordinal);
}
