namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Who does something: a kind, an id and a name. The platform knows no more, so whatever acts one day, a terminal or an
/// integration, is another <paramref name="Type"/> and no change here.
/// </summary>
/// <param name="Type">The kind: one of the constants, or the one of whoever authenticates it.</param>
/// <param name="Id">Which one, as whoever knows that kind calls it.</param>
/// <param name="Name">How a person would call it. It is personal data: it is never logged and never sent.</param>
public sealed record Actor(string Type, string? Id, string? Name)
{
    /// <summary>Somebody who signed in.</summary>
    public const string PersonType = "person";

    /// <summary>The platform itself.</summary>
    public const string SystemType = "system";

    /// <summary>Whoever runs the platform, by hand.</summary>
    public const string OperatorType = "operator";

    /// <summary>Nobody that is known.</summary>
    public const string AnonymousType = "anonymous";

    public static Actor System { get; } = new(SystemType, Id: null, Name: null);

    public static Actor Anonymous { get; } = new(AnonymousType, Id: null, Name: null);

    public ActorReference Reference => new(Type, Id);

    public static Actor Person(string id, string? name) => new(PersonType, id, name);

    /// <param name="name">What they say they are called: nobody checks it, and there is no id.</param>
    /// <summary>Whoever runs a command on the server.</summary>
    public static Actor Operator(string name) => new(OperatorType, Id: null, name);

    /// <summary>The actor of a principal of which nothing else is known.</summary>
    public static Actor Of(PrincipalKind kind, string? subject) =>
        kind switch
        {
            PrincipalKind.User => new(PersonType, subject, Name: null),
            PrincipalKind.System => System,
            _ => Anonymous,
        };

    /// <summary>
    /// The actor as whoever started what follows from this; <see langword="null"/> for the platform and for nobody, who
    /// start nothing a person could be asked about.
    /// </summary>
    public ActorReference? AsInitiator() => Type is SystemType or AnonymousType ? null : Reference;

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => $"{Type}:{Id}";
}
