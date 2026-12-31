using System.Text.Json.Serialization;
using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Legal.AcceptLegalDocument.AcceptLegalDocument;

namespace Frappe.Identity.Presentation.Legal.AcceptLegalDocument;

/// <summary>What the person was shown and accepts.</summary>
/// <param name="Document">Which document.</param>
/// <param name="Version">The version they were shown: the one in force.</param>
internal sealed record AcceptLegalDocumentRequest(
    [property: JsonRequired] LegalDocumentKind Document,
    [property: MapsTo<DocumentVersion>] string Version
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var document = v.Field("document", Enum.IsDefined(Document) ? Result.Of(Document) : LegalErrors.Unknown);
        var version = v.Field("version", DocumentVersion.Create(Version));
        return v.Build(() => new Command(document, version));
    }
}
