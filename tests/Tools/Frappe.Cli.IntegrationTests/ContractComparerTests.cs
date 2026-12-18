using System.Text.Json.Nodes;
using Frappe.Cli.Contracts;

namespace Frappe.Cli.IntegrationTests;

public sealed class ContractComparerTests
{
    private const string Subject = "frappe.widgets.widget.assembled.v1";

    [Test]
    public async Task SameContracts_AndANewMessage_AreCompatible()
    {
        var before = ContractDocument.Messages(AllModules.Descriptors);
        var after = Copy(before);
        after["frappe.widgets.widget.assembled.v2"] = after[Subject]!.DeepClone();

        await Assert.That(before.ContainsKey(Subject)).IsTrue();
        await Assert.That(ContractComparer.Compare(before, after)).IsEmpty();
    }

    [Test]
    public async Task NewOptionalProperty_IsCompatible()
    {
        var found = CompareAfter(schema => schema["properties"]!["color"] = new JsonObject { ["type"] = "string" });

        await Assert.That(found).IsEmpty();
    }

    [Test]
    public async Task NewRequiredProperty_IsBreaking()
    {
        var found = CompareAfter(schema =>
        {
            schema["properties"]!["color"] = new JsonObject { ["type"] = "string" };
            schema["required"]!.AsArray().Add("color");
        });

        await Assert.That(found).IsEquivalentTo([$"{Subject}.color: a new property must be optional."]);
    }

    [Test]
    public async Task RemovedProperty_IsBreaking_AndSoIsARename()
    {
        var found = CompareAfter(schema =>
        {
            var properties = schema["properties"]!.AsObject();
            var name = properties["name"]!.DeepClone();
            properties.Remove("name");
            properties["title"] = name;
        });

        await Assert.That(found).IsEquivalentTo([$"{Subject}.name: the property was removed."]);
    }

    [Test]
    public async Task ChangedType_IsBreaking_WhereverItIsNested()
    {
        var nested = JsonNode.Parse(
            """{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"}}}}"""
        )!;
        var before = Document(schema => schema["properties"]!["lines"] = nested.DeepClone());
        var after = Copy(before);
        after[Subject]!["schema"]!["properties"]!["lines"]!["items"]!["properties"]!["id"]!["type"] = "integer";

        var found = ContractComparer.Compare(before, after);

        await Assert
            .That(found)
            .IsEquivalentTo([$"{Subject}.lines[].id: 'type' changed from \"string\" to \"integer\"."]);
    }

    [Test]
    public async Task PropertyThatStopsBeingRequired_IsBreaking_BecauseReadersRelyOnIt()
    {
        var found = CompareAfter(schema => schema["required"]!.AsArray().RemoveAt(0));

        await Assert.That(found.Single()).EndsWith("the property is no longer required.");
    }

    [Test]
    public async Task EventThatBecomesGlobal_OrStopsBeingGlobal_IsBreaking()
    {
        const string global = "frappe.widgets.material.repriced.v1";
        var before = ContractDocument.Messages(AllModules.Descriptors);
        var after = Copy(before);
        after[Subject]!["global"] = true;
        after[global]!.AsObject().Remove("global");

        await Assert.That(before[global]!["global"]!.GetValue<bool>()).IsTrue();
        await Assert
            .That(ContractComparer.Compare(before, after))
            .IsEquivalentTo([
                $"{Subject}: the event belonged to a tenant and is now global.",
                $"{global}: the event was global and now belongs to a tenant.",
            ]);
    }

    [Test]
    public async Task RemovedMessage_IsBreaking()
    {
        var after = ContractDocument.Messages(AllModules.Descriptors);
        var before = Copy(after);
        after.Remove(Subject);

        await Assert
            .That(ContractComparer.Compare(before, after))
            .IsEquivalentTo([$"{Subject}: the message was removed."]);
    }

    [Test]
    public async Task Command_ExitsWithOne_AndNamesTheChange_OnlyWhenItBreaks()
    {
        var folder = Directory.CreateTempSubdirectory("frappe-contracts-");
        try
        {
            var before = ContractDocument.Messages(AllModules.Descriptors);
            var after = Copy(before);
            after.Remove(Subject);
            var old = Path.Combine(folder.FullName, "before.json");
            var current = Path.Combine(folder.FullName, "after.json");
            await File.WriteAllTextAsync(old, ContractDocument.Write(before));
            await File.WriteAllTextAsync(current, ContractDocument.Write(after));
            await using StringWriter output = new();

            var same = await ContractsCommand.CompareAsync(old, old, output, CancellationToken.None);
            var broken = await ContractsCommand.CompareAsync(old, current, output, CancellationToken.None);

            await Assert.That(same).IsEqualTo(0);
            await Assert.That(broken).IsEqualTo(1);
            await Assert.That(output.ToString()).Contains(Subject);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static IReadOnlyList<string> CompareAfter(Action<JsonObject> change) =>
        ContractComparer.Compare(ContractDocument.Messages(AllModules.Descriptors), Document(change));

    private static JsonObject Document(Action<JsonObject> change)
    {
        var document = ContractDocument.Messages(AllModules.Descriptors);
        change(document[Subject]!["schema"]!.AsObject());
        return document;
    }

    private static JsonObject Copy(JsonObject document) => document.DeepClone().AsObject();
}
