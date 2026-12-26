using Frappe.Platform.Triggers;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Keeps what the pipeline tells the audit, and what was going on when it did.</summary>
internal sealed class FakeAuditRecorder(UnitOfWorkLog unitOfWork) : IAuditRecorder
{
    public List<AuditNotice> Notices { get; } = [];

    /// <summary>What had happened to the units of work by then: none is open while something is recorded.</summary>
    public List<string> LastStep { get; } = [];

    /// <summary>Whether a caller who leaves takes the entry with them.</summary>
    public List<bool> CanBeCancelled { get; } = [];

    public bool IsDown { get; set; }

    public ValueTask<bool> RecordAsync(AuditNotice notice, CancellationToken cancellationToken)
    {
        Notices.Add(notice);
        unitOfWork.OpenWhenAnotherConnectionWasAsked.Add(unitOfWork.Open);
        LastStep.Add(unitOfWork.Entries[^1]);
        CanBeCancelled.Add(cancellationToken.CanBeCanceled);
        return ValueTask.FromResult(!IsDown);
    }
}
