using System.Globalization;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Businesses.Application.Support.RaiseCreationLimit.RaiseCreationLimit;

namespace Frappe.Businesses.Presentation.Support.RaiseCreationLimit;

/// <summary>
/// <c>raise-business-limit --person 0198... --limit 25 --reason "A chain" --by Eva</c>: how many businesses that person may
/// be the primary owner of.
/// </summary>
[OperatorCommand("raise-business-limit")]
internal sealed class RaiseCreationLimitCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = ["person", "limit"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var person = v.Field("person", PersonOption.Read(options.GetValueOrDefault("person")));
        var limit = v.Field("limit", RaisedLimit.Create(Number(options.GetValueOrDefault("limit"))));
        var command = v.Build(() => new Command(person, limit));
        return command.IsFailure ? command.Error : await handler.Handle(command.Value, cancellationToken);
    }

    private static int? Number(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
