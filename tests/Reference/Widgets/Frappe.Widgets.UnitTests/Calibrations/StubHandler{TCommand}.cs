using Frappe.Platform.Application.Abstractions;

namespace Frappe.Widgets.UnitTests.Calibrations;

/// <summary>Stands in for a handler a saga calls: counts the calls and answers what the test says.</summary>
/// <typeparam name="TCommand">The command.</typeparam>
internal sealed class StubHandler<TCommand> : ICommandHandler<TCommand, Result>
    where TCommand : ICommand<Result>
{
    public List<TCommand> Handled { get; } = [];

    public Result Answer { get; set; } = Result.Success;

    public ValueTask<Result> Handle(TCommand command, CancellationToken cancellationToken)
    {
        Handled.Add(command);
        return ValueTask.FromResult(Answer);
    }
}
