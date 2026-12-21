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

    /// <summary>How many times somebody tried to guess it, or typed it.</summary>
    public int Tries { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public DateTimeOffset ExpiresAt => SentAt + Lifetime;

    public DateTimeOffset NextAt => SentAt + Gap;

    public static EmailCode First(DateTimeOffset now) => new() { Number = 1, SentAt = now };

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>
    /// The same code again, good for as long as a new one and with the tries it had left. Only one that is no longer
    /// good is replaced: a person with two mails open types either.
    /// </summary>
    public Result SendAgain(DateTimeOffset now)
    {
        if (now < NextAt)
            return CodeErrors.TooSoon(NextAt - now);

        if (IsExpired(now) || Tries >= MaxTries)
        {
            Number++;
            Tries = 0;
        }

        SentAt = now;
        return Result.Success;
    }

    /// <summary>
    /// Counts a try. It is kept before the code is compared, so whoever sends many at once gets no more tries than
    /// whoever sends them one by one.
    /// </summary>
    public Result CountTry(DateTimeOffset now)
    {
        if (IsExpired(now))
            return CodeErrors.Expired;

        if (Tries >= MaxTries)
            return CodeErrors.Spent;

        Tries++;
        return Result.Success;
    }
}
