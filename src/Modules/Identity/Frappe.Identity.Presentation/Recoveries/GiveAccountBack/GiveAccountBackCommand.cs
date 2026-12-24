using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Identity.Application.Recoveries.GiveAccountBack.GiveAccountBack;

namespace Frappe.Identity.Presentation.Recoveries.GiveAccountBack;

/// <summary>
/// <c>give-account-back --email ana@example.com --reason "Called on Monday" --by Eva</c>: the address is the one the
/// person had before somebody changed it.
/// </summary>
[OperatorCommand("give-account-back")]
internal sealed class GiveAccountBackCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = ["email"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var email = v.Field("email", Email.Create(options.GetValueOrDefault("email")));
        var reason = v.Field("reason", OperatorNote.Create(options.GetValueOrDefault("reason")));
        var by = v.Field("by", OperatorNote.Create(options.GetValueOrDefault("by")));
        var command = v.Build(() => new Command(email, reason, by));
        return command.IsFailure ? command.Error : await handler.Handle(command.Value, cancellationToken);
    }
}
