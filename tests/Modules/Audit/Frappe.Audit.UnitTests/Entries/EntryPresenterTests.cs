using Frappe.Audit.Application.Entries;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Audit.UnitTests.Entries;

/// <summary>What of an entry reaches whoever reads it.</summary>
public sealed class EntryPresenterTests
{
    private const string OrderType = "orders.order";
    private const string ViewOrders = "orders.order.view";

    [Test]
    [Arguments(EntryPermissions.ViewChanges + " " + ViewOrders, true)]
    [Arguments(EntryPermissions.ViewChanges, false)]
    [Arguments(ViewOrders, false)]
    [Arguments("", false)]
    public async Task Values_NeedThePermissionOfTheAudit_AndTheOneOfTheThing(string held, bool shown)
    {
        var field = (await PresentAsync(Entry(), held.Split(' '))).Targets[0].Fields[0];

        await Assert.That(field.Hidden).IsEqualTo(!shown);
        await Assert.That(field.Before as string).IsEqualTo(shown ? "open" : null);
        await Assert.That(field.After as string).IsEqualTo(shown ? "closed" : null);
        await Assert.That(field.Code).IsEqualTo("status");
    }

    /// <summary>What it is called says which thing it was, and that is for whoever may see that kind of thing.</summary>
    [Test]
    [Arguments(ViewOrders, "Table 4")]
    [Arguments(EntryPermissions.ViewChanges, null)]
    [Arguments("", null)]
    public async Task Name_NeedsThePermissionOfTheThing_AndNoOther(string held, string? name)
    {
        var target = (await PresentAsync(Entry(), held.Split(' '))).Targets[0];

        await Assert.That(target.Name).IsEqualTo(name);
        await Assert.That(target.Id).IsEqualTo("1");
    }

    [Test]
    public async Task ValueNobodyAnswersFor_IsShownToNobody()
    {
        var entry = Entry() with { Targets = [Target("gone.thing")] };

        var field = (await PresentAsync(entry, [EntryPermissions.ViewChanges, ViewOrders])).Targets[0].Fields[0];

        await Assert.That(field.Hidden).IsTrue();
        await Assert.That(field.After).IsNull();
    }

    [Test]
    public async Task Reason_IsOfWhoeverSeesTheChanges()
    {
        var entry = Entry() with { Reason = "The client asked" };

        await Assert.That((await PresentAsync(entry, [EntryPermissions.ViewChanges])).Reason).IsEqualTo(entry.Reason);
        await Assert.That((await PresentAsync(entry, [])).Reason).IsNull();
    }

    /// <summary>The key of a part is a value too: a currency, a day of the week.</summary>
    [Test]
    [Arguments(EntryPermissions.ViewChanges + " " + ViewOrders, false, "monday")]
    [Arguments(EntryPermissions.ViewChanges + " " + ViewOrders, true, "monday")]
    [Arguments(EntryPermissions.ViewChanges, false, null)]
    public async Task WhichPartItIs_IsToldToWhoeverSeesTheValues(string held, bool isHidden, string? told)
    {
        var target = Target(OrderType) with
        {
            Fields = [new("hours.opens", "monday", isHidden, isHidden ? null : "09:00", isHidden ? null : "10:00")],
        };

        var field = (await PresentAsync(Entry() with { Targets = [target] }, held.Split(' '))).Targets[0].Fields[0];

        await Assert.That(field.Part).IsEqualTo(told);
        await Assert.That(field.Hidden).IsEqualTo(isHidden || told is null);
    }

    [Test]
    public async Task WhatFollowsFromWhoeverRunsThePlatform_SaysNoReasonEither()
    {
        var entry = Entry() with
        {
            Actor = Actor.System,
            Initiator = Actor.Operator("Eva"),
            Reason = "Ana called on Monday",
        };

        var presented = await PresentAsync(entry, [EntryPermissions.ViewChanges, ViewOrders]);

        await Assert.That(presented.Reason).IsNull();
    }

    /// <summary>A tenant knows that the platform was there, and neither who nor why.</summary>
    [Test]
    [Arguments("en", "Platform support")]
    [Arguments("es", "Soporte de la plataforma")]
    public async Task WhoeverRunsThePlatform_IsItsSupport_AndSaysNoReason(string language, string name)
    {
        var entry = Entry() with
        {
            Actor = Actor.Operator("Eva"),
            Initiator = Actor.Operator("Eva"),
            Reason = "Ana called on Monday",
        };

        var presented = await PresentAsync(entry, [EntryPermissions.ViewChanges, ViewOrders], language);

        await Assert.That(presented.Actor).IsEqualTo(new AuditEntryActor(Actor.OperatorType, null, name));
        await Assert.That(presented.Initiator).IsEqualTo(presented.Actor);
        await Assert.That(presented.Reason).IsNull();
    }

    private static async Task<AuditEntryResponse> PresentAsync(
        AuditLogEntry entry,
        string[] held,
        string language = "en"
    )
    {
        var presenter = new EntryPresenter(new Catalog(), new Caller(held), new Speaks(language));
        return (await presenter.PresentAsync([entry], CancellationToken.None)).Single();
    }

    private static AuditLogEntry Entry() =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OccurredAt = DateTimeOffset.UnixEpoch,
            Kind = AuditEntryKind.Change,
            Result = AuditEntryResult.Success,
            Action = "orders.close_order",
            OperationId = Guid.CreateVersion7(),
            Actor = Actor.Person("ana", "Ana"),
            Repeated = 1,
            Targets = [Target(OrderType)],
            TargetCount = 1,
        };

    private static AuditLogTarget Target(string type) =>
        new(type, "1", "Table 4", AuditTargetChange.Changed, [new("status", null, IsHidden: false, "open", "closed")]);

    private sealed class Catalog : IAuditCatalog
    {
        public string TextOfAction(string action, Locale locale) => action;

        public string TextOfTarget(string type, Locale locale) => type;

        public string TextOfField(string type, string field, Locale locale) => field;

        public string? PermissionFor(string type) =>
            string.Equals(type, OrderType, StringComparison.Ordinal) ? ViewOrders : null;
    }

    private sealed class Caller(string[] held) : ICallerPermissions
    {
        public ValueTask<bool> HoldAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(held.Contains(permission, StringComparer.Ordinal));
    }

    private sealed class Speaks(string language) : ICurrentLocale
    {
        public Locale Locale { get; } = Locale.Create(language).Value;
    }
}
