using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>Why a branch closes: for a while, or for good.</summary>
internal sealed class ClosingReason : Option<ClosingReasonCode>
{
    private ClosingReason(ClosingReasonCode id, LocalizedText name, int position, bool isForGood)
        : base(id, name, position) => IsForGood = isForGood;

    public bool IsForGood { get; private set; }

    public static ClosingReason List(ClosingReasonCode code, LocalizedText name, int position, bool isForGood) =>
        new(code, name, position, isForGood);

    public void Become(LocalizedText name, int position, bool isForGood)
    {
        Offer(name, position);
        IsForGood = isForGood;
    }
}
