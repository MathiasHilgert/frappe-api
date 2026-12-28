using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Businesses.Application.Support.SuspendBusiness.SuspendBusiness;

namespace Frappe.Businesses.Presentation.Support.SuspendBusiness;

/// <summary>
/// <c>suspend-business --tenant 0198... --category identity --reason "The name is of another one" --by Eva</c>: its owners
/// are told the text of the category, and never the reason.
/// </summary>
[OperatorCommand("suspend-business", InTenant = true)]
internal sealed class SuspendBusinessCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    private const string UnknownCategoryCode = "businesses.suspension.unknown_category";

    public IReadOnlyCollection<string> Options { get; } = ["category"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var reason = v.Field("category", ReasonOf(options.GetValueOrDefault("category")));
        var command = v.Build(() => new Command(reason));
        return command.IsFailure ? command.Error : await handler.Handle(command.Value, cancellationToken);
    }

    private static Result<SuspensionReason> ReasonOf(string? category) =>
        category switch
        {
            "identity" => SuspensionReason.Identity,
            "misuse" => SuspensionReason.Misuse,
            "security" => SuspensionReason.Security,
            "review" => SuspensionReason.Review,
            _ => Error.Validation(UnknownCategoryCode, "It is identity, misuse, security or review."),
        };
}
