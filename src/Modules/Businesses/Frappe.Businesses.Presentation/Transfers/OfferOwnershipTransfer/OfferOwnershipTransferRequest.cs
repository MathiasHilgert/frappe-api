using System.Text.Json.Serialization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Transfers.OfferOwnershipTransfer.OfferOwnershipTransfer;

namespace Frappe.Businesses.Presentation.Transfers.OfferOwnershipTransfer;

/// <summary>Whom the business is offered to.</summary>
/// <param name="PersonId">One of its owners.</param>
internal sealed record OfferOwnershipTransferRequest([property: JsonRequired] Guid PersonId)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var person = v.Id("personId", PersonId);
        return v.Build(() => new Command(new(person)));
    }
}
