namespace Frappe.Cli.Scaffolding;

/// <summary>A command on an aggregate and the names that follow: what it does, and what is true once it is done.</summary>
internal sealed record UseCase
{
    private UseCase(Aggregate aggregate, string name, string verb, string fact)
    {
        Aggregate = aggregate;
        Name = name;
        Verb = verb;
        Fact = fact;
    }

    public Aggregate Aggregate { get; }

    /// <summary>The command, for example <c>PlaceOrder</c>.</summary>
    public string Name { get; }

    /// <summary>The command without its aggregate, which is the method of the aggregate: <c>Place</c>.</summary>
    public string Verb { get; }

    /// <summary>The same once it happened: <c>Placed</c>.</summary>
    public string Fact { get; }

    /// <summary>The domain event: <c>OrderPlaced</c>.</summary>
    public string Event => Aggregate.Name + Fact;

    public string Moment => Fact + "At";

    public string Permission => $"{Aggregate.Contract}.{Words.Snake(Verb)}";

    public string EventName => $"{Aggregate.Contract}.{Words.Snake(Fact)}";

    /// <summary>Derives every name from the command's.</summary>
    /// <param name="aggregate">The aggregate it changes.</param>
    /// <param name="name">An imperative verb and a noun, such as <c>PlaceOrder</c> or <c>ChangeOrderTable</c>.</param>
    /// <param name="domainEvent">The event it raises, when the rules of English do not give the right one.</param>
    public static UseCase Of(Aggregate aggregate, string name, string? domainEvent = null)
    {
        if (!Words.IsPascal(name))
            throw new InvalidOperationException(
                $"'{name}' is not a name in PascalCase, for example Place{aggregate.Name}."
            );

        var verb = name.Replace(aggregate.Name, string.Empty, StringComparison.Ordinal);
        if (verb.Length == 0)
            throw new InvalidOperationException(
                $"'{name}' has no verb. A command says what to do: Place{aggregate.Name}."
            );
        if (domainEvent is null)
        {
            var words = Words.Split(verb);
            return new(aggregate, name, verb, string.Concat(words.Skip(1)) + Words.Participle(words[0]));
        }

        if (
            !domainEvent.StartsWith(aggregate.Name, StringComparison.Ordinal)
            || domainEvent.Length == aggregate.Name.Length
        )
            throw new InvalidOperationException(
                $"The event '{domainEvent}' must start with {aggregate.Name} and say what happened."
            );

        return new(aggregate, name, verb, domainEvent[aggregate.Name.Length..]);
    }

    public string Folder(string layer) => Path.Combine(layer, Aggregate.Plural, Name);

    public string Namespace(string layer) => $"{Aggregate.Namespace(layer)}.{Name}";
}
