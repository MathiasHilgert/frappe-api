using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Presentation.Branches.CreateBranch;
using Frappe.Branches.Presentation.Branches.EditBranch;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Branches;

public sealed class BranchRequestTests
{
    [Test]
    public async Task Creation_BecomesTheCommand()
    {
        var command = new CreateBranchRequest(" Palermo ", "AR-02000010", "dining_room").ToCommand().Value;

        await Assert.That(command.Name).IsEqualTo(Name("Palermo"));
        await Assert
            .That((command.Type!.Value.Value, command.Locality.Value))
            .IsEqualTo(("dining_room", "AR-02000010"));
    }

    [Test]
    public async Task Creation_TellsEveryMistakeAtOnce()
    {
        var refused = new CreateBranchRequest(string.Empty, "?", "Dining").ToCommand();

        await Assert
            .That(refused.Error.FieldErrors.Select(error => (error.Field, error.Code)))
            .IsEquivalentTo([
                ("name", BranchName.BlankCode),
                ("type", BranchTypeCode.UnknownCode),
                ("locality", LocalityCode.UnknownCode),
            ]);
    }

    /// <summary>Exactly one of them says how it is set up.</summary>
    [Test]
    public async Task Creation_TakesItsTypeOrAnotherBranch()
    {
        var other = Guid.CreateVersion7();

        var copy = new CreateBranchRequest("Palermo", "AR-02000010", CopyFrom: other).ToCommand().Value;
        var both = new CreateBranchRequest("Palermo", "AR-02000010", "dining_room", other).ToCommand();
        var none = new CreateBranchRequest("Palermo", "AR-02000010").ToCommand();

        await Assert.That((copy.Type, copy.CopyFrom)).IsEqualTo((null, new BranchId(other)));
        foreach (var refused in new[] { both, none })
        {
            await Assert
                .That(refused.Error.FieldErrors.Select(error => (error.Field, error.Code)))
                .IsEquivalentTo([("type", BranchErrors.TypeOrCopyCode)]);
        }
    }

    [Test]
    public async Task Edition_SaysOnlyWhatIsSent()
    {
        var id = BranchId.New();

        var one = new EditBranchRequest { Tags = ["wifi", "patio"] }
            .ToCommand(id)
            .Value;
        var none = new EditBranchRequest().ToCommand(id).Value;

        await Assert.That(one.BranchId).IsEqualTo(id);
        await Assert.That(string.Join(' ', one.Changes.Tags!.Select(tag => tag.Value))).IsEqualTo("wifi patio");
        await Assert.That(one.Changes with { Tags = null }).IsEqualTo(new BranchChanges());
        await Assert.That(none.Changes).IsEqualTo(new BranchChanges());
    }

    /// <summary>Nothing here may be empty but the lists, which <see langword="null"/> empties.</summary>
    [Test]
    public async Task Edition_WithNothingInAField_IsRefused_AndAListIsEmptied()
    {
        var refused = new EditBranchRequest
        {
            Name = null,
            Type = null,
            Currency = null,
            Language = null,
        }.ToCommand(BranchId.New());
        var emptied = new EditBranchRequest { Offers = null, Tags = null }
            .ToCommand(BranchId.New())
            .Value;

        await Assert
            .That(string.Join(' ', refused.Error.FieldErrors.Select(error => error.Field)))
            .IsEqualTo("name type currency language");
        await Assert.That(emptied.Changes.Offers!).IsEmpty();
        await Assert.That(emptied.Changes.Tags!).IsEmpty();
    }

    [Test]
    public async Task Edition_NamesEachWrongOneByItsPlace_AndDoesNotLookIntoALongList()
    {
        var wrong = new EditBranchRequest { Offers = ["eatIn", "drive"], Tags = ["wifi", "?"] }.ToCommand(
            BranchId.New()
        );
        var many = new EditBranchRequest
        {
            Offers = ["?", "?", "?", "?"],
            Tags = [.. Enumerable.Repeat("?", BranchErrors.MaxTags + 1)],
        }.ToCommand(BranchId.New());

        await Assert
            .That(string.Join(' ', wrong.Error.FieldErrors.Select(error => error.Field)))
            .IsEqualTo("offers[1] tags[1]");
        await Assert
            .That(string.Join(' ', many.Error.FieldErrors.Select(error => error.Field)))
            .IsEqualTo("offers tags");
    }
}
