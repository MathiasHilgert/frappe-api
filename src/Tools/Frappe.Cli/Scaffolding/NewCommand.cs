using System.CommandLine;
using Frappe.Cli.Migrations;

namespace Frappe.Cli.Scaffolding;

/// <summary>Reads what to create from the command line, writes it, and says what is left for a person to do.</summary>
internal static class NewCommand
{
    private static readonly Argument<string> Module = new("module") { Description = "The module, for example Orders." };

    private static readonly Option<string> Aggregate = new("--aggregate", "-a")
    {
        Description = "The aggregate it works on, in singular: Order.",
        Required = true,
    };

    private static readonly Option<string?> Noun = new("--noun")
    {
        Description =
            "What happens to the aggregate, which the route of a change ends with: Archival for ArchiveWidget.",
    };

    public static Command Create() =>
        new("new", "Creates code that builds, passes its tests and is wired into the repository.")
        {
            NewModule(),
            UseCaseCommand(),
            Query(),
            Event(),
            Subscriber(),
            Job(),
            Saga(),
            Endpoint(),
        };

    private static Command NewModule()
    {
        Argument<string> name = new("name") { Description = "Its name in plural and PascalCase: Orders." };
        Option<string> owner = new("--owner")
        {
            Description = "The GitHub team or user that owns it.",
            Required = true,
        };
        return Verb(
            new("module", "Creates a module: five projects, two test projects and its first migration.")
            {
                name,
                owner,
            },
            async (parse, files, cancellationToken) =>
            {
                var module = ModuleGenerator.Generate(
                    files,
                    parse.GetRequiredValue(name),
                    parse.GetRequiredValue(owner)
                );
                await files.SaveAsync(Console.Out, cancellationToken);
                await RestoreAsync(files, cancellationToken);
                if (await MigrationScaffolder.AddAsync(module.Name, "Initial", cancellationToken) != 0)
                    throw new InvalidOperationException("The module was created but its first migration was not.");

                return
                [
                    $"create its first aggregate: just new command {module.Name} Create<Thing> --aggregate <Thing>",
                ];
            }
        );
    }

    private static Command UseCaseCommand()
    {
        Argument<string> name = new("name") { Description = "A verb and the aggregate: PlaceOrder." };
        Option<string?> domainEvent = new("--event")
        {
            Description = "The domain event it raises, when the past tense the tool guesses is wrong.",
        };
        Option<bool> system = new("--system")
        {
            Description = "Only the platform runs it: no permission and no endpoint. A subscriber or a saga calls it.",
        };
        return Verb(
            new("command", "Creates a command, and with the first one its aggregate.")
            {
                Module,
                name,
                Aggregate,
                Noun,
                domainEvent,
                system,
            },
            async (parse, files, cancellationToken) =>
            {
                var module = Open(parse, files);
                var aggregate = Scaffolding.Aggregate.Of(module, parse.GetRequiredValue(Aggregate));
                var useCase = UseCase.Of(aggregate, parse.GetRequiredValue(name), parse.GetValue(domainEvent));
                CommandGenerator.Generate(files, useCase, parse.GetValue(system), parse.GetValue(Noun));
                await files.SaveAsync(Console.Out, cancellationToken);
                return
                [
                    $"write the rule in {aggregate.Name}.{useCase.Verb}, and its test first",
                    Migrate(module, useCase.Name),
                    "accept the new contracts: just accept-snapshots",
                ];
            }
        );
    }

    private static Command Query()
    {
        Argument<string> name = new("name") { Description = "GetOrder to read one, ListOrders to read a page." };
        Option<Paging> paging = new("--paging")
        {
            Description = "How a list is read: cursor, to scroll it, or offset, to jump between numbered pages.",
            DefaultValueFactory = _ => Paging.Cursor,
        };
        paging.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "cursor", "offset");
        return Verb(
            new("query", "Creates a query with its own query service and endpoint.")
            {
                Module,
                name,
                Aggregate,
                paging,
            },
            async (parse, files, cancellationToken) =>
            {
                var aggregate = Scaffolding
                    .Aggregate.Of(Open(parse, files), parse.GetRequiredValue(Aggregate))
                    .Required();
                QueryGenerator.Generate(files, aggregate, parse.GetRequiredValue(name), parse.GetValue(paging));
                await files.SaveAsync(Console.Out, cancellationToken);
                return
                [
                    "choose what the response shows: the record, the projection of its query service and the tests",
                ];
            }
        );
    }

    private static Command Event()
    {
        Argument<string> name = new("domain-event") { Description = "The domain event to publish: OrderPlaced." };
        return Verb(
            new("event", "Publishes a domain event to other modules as a versioned integration event.")
            {
                Module,
                name,
            },
            async (parse, files, cancellationToken) =>
            {
                var left = EventGenerator.Generate(files, Open(parse, files), parse.GetRequiredValue(name));
                await files.SaveAsync(Console.Out, cancellationToken);
                return
                [
                    .. left.Select(field =>
                        $"the event leaves out {field.Name}: other modules never see a value object"
                    ),
                    "accept the new contract: just accept-snapshots",
                ];
            }
        );
    }

    private static Command Subscriber()
    {
        Argument<string> name = new("command") { Description = "The command it runs: StartTicket." };
        Option<string> arrived = new("--on")
        {
            Description = "The integration event: OrderPlacedV1, or Orders.OrderPlacedV1 from another module.",
            Required = true,
        };
        return Verb(
            new("subscriber", "Runs a command whenever an integration event arrives.") { Module, name, arrived },
            async (parse, files, cancellationToken) =>
            {
                var module = Open(parse, files);
                var command = Message.Find(files, module, parse.GetRequiredValue(name));
                var changed = SubscriberGenerator.Generate(
                    files,
                    command,
                    IntegrationEvent.Find(files, module, parse.GetRequiredValue(arrived))
                );
                await files.SaveAsync(Console.Out, cancellationToken);
                if (changed)
                    await RestoreAsync(files, cancellationToken);
                return ["say which errors are no failure here: [AlreadyHandled] and [RetryOn] on the subscriber"];
            }
        );
    }

    private static Command Job()
    {
        Argument<string> name = new("name") { Description = "A verb and the aggregates: ExpireOrders." };
        Option<string> schedule = new("--schedule")
        {
            Description = "A Quartz cron expression, in UTC.",
            DefaultValueFactory = _ => "0 0 3 * * ?",
        };
        Option<string?> domainEvent = new("--event") { Description = "The domain event each change raises." };
        return Verb(
            new("job", "Creates a scheduled job that runs once per tenant.")
            {
                Module,
                name,
                Aggregate,
                schedule,
                domainEvent,
            },
            async (parse, files, cancellationToken) =>
            {
                var module = Open(parse, files);
                var aggregate = Scaffolding.Aggregate.Of(module, parse.GetRequiredValue(Aggregate));
                JobGenerator.Generate(
                    files,
                    aggregate,
                    parse.GetRequiredValue(name),
                    parse.GetRequiredValue(schedule),
                    parse.GetValue(domainEvent)
                );
                await files.SaveAsync(Console.Out, cancellationToken);
                return
                [
                    $"say which ones are due, in {aggregate.Name}Repository and {parse.GetRequiredValue(name)}Handler",
                    Migrate(module, parse.GetRequiredValue(name)),
                ];
            }
        );
    }

    private static Command Saga()
    {
        Argument<string> name = new("name") { Description = "The process: PrepareOrder." };
        Option<string> startedBy = new("--on")
        {
            Description = "The domain event that starts it: OrderPlaced.",
            Required = true,
        };
        Option<string> endedBy = new("--until")
        {
            Description = "The integration event that ends it: OrderServedV1, or Kitchen.TicketServedV1.",
            Required = true,
        };
        return Verb(
            new("saga", "Creates a process that waits for an event, with a timeout.")
            {
                Module,
                name,
                startedBy,
                endedBy,
            },
            async (parse, files, cancellationToken) =>
            {
                var module = Open(parse, files);
                var changed = SagaGenerator.Generate(
                    files,
                    module,
                    parse.GetRequiredValue(name),
                    parse.GetRequiredValue(startedBy),
                    parse.GetRequiredValue(endedBy)
                );
                await files.SaveAsync(Console.Out, cancellationToken);
                if (changed)
                    await RestoreAsync(files, cancellationToken);
                return
                [
                    $"choose the deadline and what a timeout does, in {parse.GetRequiredValue(name)}Saga",
                    Migrate(module, parse.GetRequiredValue(name)),
                ];
            }
        );
    }

    private static Command Endpoint()
    {
        Argument<string> name = new("use-case") { Description = "The command or query it calls: ServeOrder." };
        return Verb(
            new("endpoint", "Gives a command or a query that has no endpoint one.") { Module, name, Noun },
            async (parse, files, cancellationToken) =>
            {
                var message = Message.Find(files, Open(parse, files), parse.GetRequiredValue(name));
                EndpointGenerator.Generate(files, message with { Noun = parse.GetValue(Noun) });
                await files.SaveAsync(Console.Out, cancellationToken);
                return [];
            }
        );
    }

    /// <summary>Every verb answers the same way: what is left to do on success, one line and a failure code otherwise.</summary>
    private static Command Verb(
        Command command,
        Func<ParseResult, Workspace, CancellationToken, Task<IReadOnlyList<string>>> run
    )
    {
        command.SetAction(
            async (parse, cancellationToken) =>
            {
                try
                {
                    foreach (var next in await run(parse, new Workspace(Repository.Root()), cancellationToken))
                        await Console.Out.WriteLineAsync($"next     {next}".AsMemory(), cancellationToken);
                    return 0;
                }
                catch (InvalidOperationException refused)
                {
                    await Console.Error.WriteLineAsync(refused.Message.AsMemory(), cancellationToken);
                    return 1;
                }
            }
        );
        return command;
    }

    private static ModuleFolder Open(ParseResult parse, Workspace files) =>
        ModuleFolder.Open(files.Root, parse.GetRequiredValue(Module));

    private static string Migrate(ModuleFolder module, string name) =>
        $"once its columns are right, add the migration: just migration add {module.Name} {name}";

    private static Task RestoreAsync(Workspace files, CancellationToken cancellationToken) =>
        files.RunAsync(["restore", "Frappe.slnx", "--force-evaluate"], cancellationToken);
}
