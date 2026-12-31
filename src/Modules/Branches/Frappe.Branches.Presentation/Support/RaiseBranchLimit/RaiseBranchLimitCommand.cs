using System.Globalization;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Branches.Application.Support.RaiseBranchLimit.RaiseBranchLimit;

namespace Frappe.Branches.Presentation.Support.RaiseBranchLimit;

/// <summary>
/// <c>raise-branch-limit --tenant 0198... --limit 80 --reason "A chain" --by Eva</c>: how many branches that business
/// may have, without the ones closed for good.
/// </summary>
[OperatorCommand("raise-branch-limit", InTenant = true)]
internal sealed class RaiseBranchLimitCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = ["limit"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var maximum = v.Field("limit", RaisedMaximum.Create(Number(options.GetValueOrDefault("limit"))));
        var command = v.Build(() => new Command(maximum));
        return command.IsFailure ? command.Error : await handler.Handle(command.Value, cancellationToken);
    }

    private static int? Number(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
