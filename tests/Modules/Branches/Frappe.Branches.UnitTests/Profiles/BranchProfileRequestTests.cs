using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Presentation.Profiles.EditBranchProfile;

namespace Frappe.Branches.UnitTests.Profiles;

public sealed class BranchProfileRequestTests
{
    [Test]
    public async Task Edition_SaysOnlyWhatIsSent()
    {
        var id = BranchId.New();

        var one = new EditBranchProfileRequest { Tags = ["wifi", "patio"] }
            .ToCommand(id)
            .Value;
        var none = new EditBranchProfileRequest().ToCommand(id).Value;

        await Assert.That(one.BranchId).IsEqualTo(id);
        await Assert.That(string.Join(' ', one.Changes.Tags!.Select(tag => tag.Value))).IsEqualTo("wifi patio");
        await Assert.That(one.Changes with { Tags = null }).IsEqualTo(new BranchProfileChanges());
        await Assert.That(none.Changes).IsEqualTo(new BranchProfileChanges());
    }

    /// <summary>The language is never empty. The rest is emptied with <see langword="null"/>.</summary>
    [Test]
    public async Task Edition_WithNothingInTheLanguage_IsRefused_AndTheRestIsEmptied()
    {
        var refused = new EditBranchProfileRequest { Language = null }.ToCommand(BranchId.New());
        var emptied = new EditBranchProfileRequest
        {
            Description = null,
            Tags = null,
            Contact = null,
        }
            .ToCommand(BranchId.New())
            .Value;

        await Assert.That(refused.Error.FieldErrors.Single().Field).IsEqualTo("language");
        await Assert.That(emptied.Changes.Tags!).IsEmpty();
        await Assert
            .That((emptied.Changes.Description.IsMade, emptied.Changes.Contact.Phone.IsMade))
            .IsEqualTo((true, true));
    }

    [Test]
    public async Task Edition_NamesEachWrongOneByItsPlace_AndDoesNotLookIntoALongList()
    {
        var wrong = new EditBranchProfileRequest
        {
            Tags = ["wifi", "?"],
            Contact = new() { Phone = "1" },
        }.ToCommand(BranchId.New());
        var many = new EditBranchProfileRequest
        {
            Tags = [.. Enumerable.Repeat("?", BranchErrors.MaxTags + 1)],
        }.ToCommand(BranchId.New());

        await Assert
            .That(string.Join(' ', wrong.Error.FieldErrors.Select(error => error.Field)))
            .IsEqualTo("tags[1] contact.phone");
        await Assert.That(many.Error.FieldErrors.Single().Field).IsEqualTo("tags");
    }
}
