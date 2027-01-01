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
internal sealed class CodeTries(IUnitOfWorkScope unitOfWork, IOncePerRun once, ICodes codes)
{
    /// <param name="count">What counts the try, and says which code is being tried.</param>
    /// <param name="command">The try of this request.</param>
    /// <param name="typed">What they typed.</param>
    /// <param name="sentOf">Works out the code of this request that has a number.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <summary>Counts the try and compares. A code that is not the one that was sent is rejected.</summary>
    /// <returns>The try that was right.</returns>
    public async ValueTask<Result<CountedTry>> TakeAsync<TCount>(
        ICommandHandler<TCount, Result<CountedTry>> count,
        TCount command,
        OneTimeCode typed,
        Func<ICodes, int, OneTimeCode> sentOf,
        CancellationToken cancellationToken
    )
        where TCount : ICommand<Result<CountedTry>>
    {
        var tried = await once.RunAsync(
            typeof(TCount).Name,
            token => unitOfWork.RunAsync(inner => count.Handle(command, inner), writesInbox: false, token),
            cancellationToken
        );
        if (tried.IsFailure)
            return tried;

        return typed.IsSameAs(sentOf(codes, tried.Value.Number)) ? tried : CodeErrors.Rejected;
    }
}
