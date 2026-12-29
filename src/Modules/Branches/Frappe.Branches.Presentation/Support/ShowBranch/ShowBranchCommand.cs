using Frappe.Branches.Application.Support.ShowBranch;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Query = Frappe.Branches.Application.Support.ShowBranch.ShowBranch;

namespace Frappe.Branches.Presentation.Support.ShowBranch;

/// <summary>
/// <c>show-branch --tenant 0198... --branch 0199... --reason "It shows as closed" --by Eva | jq</c>: how it is, what has it closed now,
/// and how many branches its business has.
/// </summary>
[OperatorCommand("show-branch", InTenant = true)]
internal sealed class ShowBranchCommand(IQueryHandler<Query, Result<BranchFile>> handler, IOperatorOutput output)
    : IOperatorCommand
{
    private static readonly Error Invalid = Error.Validation(
        "branches.branch.id_invalid",
        "It is the id of a branch, as the address of its page in the console has it."
    );

    public IReadOnlyCollection<string> Options { get; } = ["branch"];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var v = new RequestValidator();
        var branch = v.Field("branch", Read(options.GetValueOrDefault("branch")));
        var query = v.Build(() => new Query(branch));
        if (query.IsFailure)
            return query.Error;

        var found = await handler.Handle(query.Value, cancellationToken);
        if (found.IsFailure)
            return found.Error;

        SupportLines.Write(output, found.Value);
        return Result.Success;
    }

    private static Result<BranchId> Read(string? text) =>
        Guid.TryParseExact(text, "D", out var id) ? new BranchId(id) : Invalid;
}
