using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Codes;

/// <summary>
/// What is known of a code that was sent by mail. The code itself is not here nor anywhere: it is worked out from the
/// request it belongs to and its number.
/// </summary>
internal sealed class EmailCode
{
    public const int MaxTries = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>How long between two mails.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromMinutes(1);

    private EmailCode() { }

    /// <summary>Which code of its request it is: another number is another code.</summary>
    public int Number { get; private set; }

    /// <summary>
    /// The times somebody tried to guess it, or typed it. Each one has a name, so the one whose answer was lost is not
    /// counted again.
    /// </summary>
    public IReadOnlyList<Guid> Tries { get; private set; } = [];

    public DateTimeOffset SentAt { get; private set; }

    public DateTimeOffset ExpiresAt => SentAt + Lifetime;

    public DateTimeOffset NextAt => SentAt + Gap;

    public static EmailCode First(DateTimeOffset now) => new() { Number = 1, SentAt = now };

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Whether giving it right would work. One that would not is not worth a mail.</summary>
    public bool IsGood(DateTimeOffset now) => !IsExpired(now) && Tries.Count < MaxTries;

    /// <summary>
    /// The same code again, good for as long as a new one and with the tries it had left. Only one that is no longer
    /// good is replaced: a person with two mails open types either.
    /// </summary>
    public Result SendAgain(DateTimeOffset now)
    {
        if (now < NextAt)
            return CodeErrors.TooSoon(NextAt - now);

        if (!IsGood(now))
        {
            Number++;
            Tries = [];
        }

        SentAt = now;
        return Result.Success;
    }

    /// <summary>
    /// Counts a try. It is kept before the code is compared, so whoever sends many at once gets no more tries than
    /// whoever sends them one by one.
    /// </summary>
    /// <param name="attempt">Which try it is. The same one again is counted once.</param>
    /// <param name="now">When.</param>
    public Result CountTry(Guid attempt, DateTimeOffset now)
    {
        if (Tries.Contains(attempt))
            return Result.Success;

        if (IsExpired(now))
            return CodeErrors.Expired;

        if (Tries.Count >= MaxTries)
            return CodeErrors.Spent;

        Tries = [.. Tries, attempt];
        return Result.Success;
    }
}
