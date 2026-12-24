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
        var seen = await SeenAsync(entries, cancellationToken);
        return [.. entries.Select(entry => Present(entry, seesChanges, seen))];
    }

    private static bool IsOperator(Actor? actor) =>
        string.Equals(actor?.Type, Actor.OperatorType, StringComparison.Ordinal);

    /// <summary>The kinds of thing the caller could see by other means: the audit is no way around their permissions.</summary>
    private async Task<HashSet<string>> SeenAsync(
        IReadOnlyList<AuditLogEntry> entries,
        CancellationToken cancellationToken
    )
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        var types = entries.SelectMany(entry => entry.Targets).Select(target => target.Type);
        foreach (var type in types.Distinct(StringComparer.Ordinal))
        {
            if (catalog.PermissionFor(type) is { } permission && await caller.HoldAsync(permission, cancellationToken))
                seen.Add(type);
        }

        return seen;
    }

    private AuditEntryResponse Present(AuditLogEntry entry, bool seesChanges, HashSet<string> seen)
    {
        // What whoever runs the platform wrote is for them, also in what follows from it: it may name somebody else.
        var reason = seesChanges && !IsOperator(entry.Actor) && !IsOperator(entry.Initiator) ? entry.Reason : null;
        var targets = entry.Targets.Select(target => TargetOf(target, seen.Contains(target.Type), seesChanges));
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

    /// <summary>
    /// Whoever could see it is told what it is called. What it was before and after asks to see changes as well.
    /// </summary>
    private AuditEntryTarget TargetOf(AuditLogTarget target, bool isSeen, bool seesChanges) =>
        new(
            new(target.Type, catalog.TextOfTarget(target.Type, locale.Locale)),
            target.Id,
            isSeen ? target.Name : null,
            target.Change,
            [.. target.Fields.Select(field => FieldOf(target.Type, field, isSeen && seesChanges))]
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
