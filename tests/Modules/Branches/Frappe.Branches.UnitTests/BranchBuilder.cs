using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.UnitTests;

/// <summary>Palermo, as it is born: a dining room in Buenos Aires.</summary>
internal static class BranchBuilder
{
    public static readonly DateTimeOffset Now = new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero);

    public static readonly DateOnly Today = new(2027, 1, 4);

    public static readonly Locale Spanish = Locale.Create("es").Value;

    public static BranchName Name(string value) => BranchName.Create(value).Value;

    public static BranchTypeCode Type(string code) => BranchTypeCode.Create(code).Value;

    public static TagCode Tag(string code) => TagCode.Create(code).Value;

    public static BranchDraft Draft(string name = "Palermo") =>
        new(
            Name(name),
            Type("dining_room"),
            [Service.Pickup, Service.EatIn, Service.Pickup],
            IsAddressPublic: true,
            new("AR"),
            new("AR-02000010"),
            new("ARS")
        );

    /// <summary>One that is there already: what happened to it before was told.</summary>
    public static Branch Palermo()
    {
        var branch = Branch.Create(BranchId.New(), Draft(), Now);
        ((IAggregateRoot)branch).ClearDomainEvents();
        return branch;
    }

    /// <summary>What a branch that nobody described yet tells of itself.</summary>
    public static BranchProfile Profile() => BranchProfile.Of(BranchId.New(), Spanish, []);

    /// <summary>
    /// One that works, and has since it was put in service. It is brought there by hand, as the database would.
    /// </summary>
    public static Branch InService()
    {
        var branch = Palermo();
        typeof(Branch).GetProperty(nameof(Branch.LaunchedAt))!.SetValue(branch, Now);
        typeof(Branch).GetProperty(nameof(Branch.FirstLaunchedAt))!.SetValue(branch, Now);
        return branch;
    }

    /// <summary>Of what a test does on the way to what it looks at: it has to go well.</summary>
    public static void Must(Result done)
    {
        if (done.IsFailure)
            throw new InvalidOperationException(done.Error.Message);
    }

    /// <inheritdoc cref="Must(Result)"/>
    public static T Must<T>(Result<T> done) =>
        done.IsSuccess ? done.Value : throw new InvalidOperationException(done.Error.Message);

    public static IReadOnlyList<IDomainEvent> Events(this IAggregateRoot aggregate) => aggregate.DomainEvents;
}
