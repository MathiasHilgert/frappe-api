using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Codes;

/// <summary>
/// A code that somebody typed, against the one that was sent. The try is counted and committed before they are compared:
/// a thousand requests at once get five tries, like a thousand one after another. It is counted once however often the
/// platform has to run the request again. Every code that somebody types is tried here.
/// </summary>
internal sealed class CodeTries(IUnitOfWorkScope unitOfWork, IOncePerRun once, ICodes codes, ICodeFailures failures)
{
    /// <summary>
    /// Counts the try, compares, and does what the code opens. A code that is not the one that was sent is rejected. The wrong
    /// ones before it stop counting once all of it is done, and not when it is only right.
    /// </summary>
    /// <param name="count">What counts the try, and says which code is being tried.</param>
    /// <param name="command">The try of this request.</param>
    /// <param name="typed">What they typed.</param>
    /// <param name="sentOf">Works out the code of this request that has a number.</param>
    /// <param name="opens">What is done with the try that was right.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public async ValueTask<TOutcome> UseAsync<TCount, TOutcome>(
        ICommandHandler<TCount, Result<CountedTry>> count,
        TCount command,
        OneTimeCode typed,
        Func<ICodes, int, OneTimeCode> sentOf,
        Func<CountedTry, CancellationToken, ValueTask<TOutcome>> opens,
        CancellationToken cancellationToken
    )
        where TCount : ICommand<Result<CountedTry>>
        where TOutcome : IOutcome<TOutcome>
    {
        var tried = await once.RunAsync(
            typeof(TCount).Name,
            token => unitOfWork.RunAsync(inner => count.Handle(command, inner), writesInbox: false, token),
            cancellationToken
        );
        if (tried.IsFailure)
            return TOutcome.Failure(tried.Error);

        if (!typed.IsSameAs(sentOf(codes, tried.Value.Number)))
            return TOutcome.Failure(CodeErrors.Rejected);

        var done = await opens(tried.Value, cancellationToken);
        if (done.IsSuccess)
            await failures.ForgetAsync(tried.Value.Address, cancellationToken);

        return done;
    }
}
