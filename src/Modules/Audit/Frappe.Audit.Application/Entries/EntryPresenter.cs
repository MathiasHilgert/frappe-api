using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;

namespace Frappe.Audit.Application.Entries;

/// <summary>Turns entries into what the caller may see of them, in their language.</summary>
internal sealed class EntryPresenter(IAuditCatalog catalog, ICallerPermissions caller, ICurrentLocale locale)
{
    public async Task<IReadOnlyList<AuditEntryResponse>> PresentAsync(
        IReadOnlyList<AuditLogEntry> entries,
        CancellationToken cancellationToken
    )
    {
        var seesChanges = await caller.HoldAsync(EntryPermissions.ViewChanges, cancellationToken);
        var shown = await ShownAsync(seesChanges ? entries : [], cancellationToken);
        return [.. entries.Select(entry => Present(entry, seesChanges, shown))];
    }

    private static bool IsOperator(Actor? actor) =>
        string.Equals(actor?.Type, Actor.OperatorType, StringComparison.Ordinal);

    /// <summary>The kinds of thing whose values the caller may see: those they could see by other means.</summary>
    private async Task<HashSet<string>> ShownAsync(
        IReadOnlyList<AuditLogEntry> entries,
        CancellationToken cancellationToken
    )
    {
        HashSet<string> shown = new(StringComparer.Ordinal);
        var types = entries.SelectMany(entry => entry.Targets).Select(target => target.Type);
        foreach (var type in types.Distinct(StringComparer.Ordinal))
        {
            if (catalog.PermissionFor(type) is { } permission && await caller.HoldAsync(permission, cancellationToken))
                shown.Add(type);
        }

        return shown;
    }

    private AuditEntryResponse Present(AuditLogEntry entry, bool seesChanges, HashSet<string> shown)
    {
        // What whoever runs the platform wrote is for them, also in what follows from it: it may name somebody else.
        var reason = seesChanges && !IsOperator(entry.Actor) && !IsOperator(entry.Initiator) ? entry.Reason : null;
        var targets = entry.Targets.Select(target => TargetOf(target, shown.Contains(target.Type)));
        return new(
            entry.Id,
            entry.OccurredAt,
            entry.Kind,
            entry.Result,
            new(entry.Action, catalog.TextOfAction(entry.Action, locale.Locale)),
            entry.OperationId,
            WhoIs(entry.Actor),
            entry.Initiator is { } initiator ? WhoIs(initiator) : null,
            entry.Device,
            reason,
            entry.Repeated,
            [.. targets],
            entry.TargetCount
        );
    }

    private AuditEntryTarget TargetOf(AuditLogTarget target, bool isShown) =>
        new(
            new(target.Type, catalog.TextOfTarget(target.Type, locale.Locale)),
            target.Id,
            target.Name,
            target.Change,
            [.. target.Fields.Select(field => FieldOf(target.Type, field, isShown))]
        );

    /// <summary>
    /// Which part it is of is the key of that part, which is a value as any other: it goes when the values do. The audit may
    /// hide a value from everybody, and then who may see the rest still sees of which part it is.
    /// </summary>
    private AuditEntryField FieldOf(string type, AuditLogField field, bool isShown)
    {
        var hasValues = isShown && !field.IsHidden;
        return new(
            field.Code,
            catalog.TextOfField(type, field.Code, locale.Locale),
            isShown ? field.Part : null,
            Hidden: !hasValues,
            hasValues ? field.Before : null,
            hasValues ? field.After : null
        );
    }

    /// <summary>Who of the platform it was is not told to a tenant: only that it was the platform.</summary>
    private AuditEntryActor WhoIs(Actor actor)
    {
        var texts = Texts.Of(ActorTexts.ResourceManager, locale.Locale);
        return actor.Type switch
        {
            Actor.OperatorType => new(actor.Type, Id: null, texts.Get(nameof(ActorTexts.Operator))),
            Actor.SystemType => new(actor.Type, actor.Id, texts.Get(nameof(ActorTexts.System))),
            _ => new(actor.Type, actor.Id, actor.Name),
        };
    }
}
