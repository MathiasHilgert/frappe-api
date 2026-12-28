using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Businesses.Application.Support.UndoTakeover.UndoTakeover;

namespace Frappe.Businesses.Presentation.Support.UndoTakeover;

/// <summary>
/// <c>undo-takeover --tenant 0198... --person 0197... --reason "The account was stolen" --by Eva</c>, once
/// <c>give-account-back</c> was run for that person: the business is theirs again, and whoever came in meanwhile is out.
/// </summary>
[OperatorCommand("undo-takeover", InTenant = true)]
internal sealed class UndoTakeoverCommand(
    ICommandHandler<Command, Result<TakeoverUndone>> handler,
    IOperatorOutput output
) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = ["person"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var person = v.Field("person", PersonOption.Read(options.GetValueOrDefault("person")));
        var command = v.Build(() => new Command(person));
        if (command.IsFailure)
            return command.Error;

        var undone = await handler.Handle(command.Value, cancellationToken);
        if (undone.IsFailure)
            return undone.Error;

        SupportLines.Write(
            output,
            new
            {
                previousOwner = undone.Value.PreviousOwnerId?.Value,
                takenOut = undone.Value.Out.Select(one => one.Value),
            }
        );
        return Result.Success;
    }
}
