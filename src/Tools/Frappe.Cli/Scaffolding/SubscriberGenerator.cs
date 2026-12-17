namespace Frappe.Cli.Scaffolding;

/// <summary>Runs a command whenever an integration event arrives, from this module or from another one.</summary>
internal static class SubscriberGenerator
{
    /// <summary>Creates the subscriber of a command that exists, and the test that a repeated event runs it once.</summary>
    /// <returns>Whether a project reference was added, which changes the lock files.</returns>
    public static bool Generate(Workspace files, Message command, IntegrationEvent arrived)
    {
        if (command.IsQuery || command.Value is not null)
            throw new InvalidOperationException(
                $"{command.Name} answers something, and nobody waits for a subscriber's answer."
            );

        var arguments = command.Fields.Select(field => Argument(field, arrived)).ToList();
        var module = command.Module;
        var usings = new List<string>
        {
            Namespaces.Abstractions,
            Namespaces.Messaging,
            Namespaces.Primitives,
            arrived.Namespace,
            $"Command = {command.Namespace("Application")}.{command.Name}",
        };
        usings.AddRange(command.Fields.Where(field => field.Kind == FieldKind.Id).Select(field => field.Namespace!));
        files.Create(
            Path.Combine(command.Folder(module.Presentation), arrived.Fact + "Subscriber.cs"),
            CodeFile.Write(
                command.Namespace("Presentation"),
                usings,
                $$"""
                internal sealed class {{arrived.Fact}}Subscriber(ICommandHandler<Command, Result> handler) : ISubscriber<{{arrived.Name}}>
                {
                    public ValueTask<Result> Handle(IncomingMessage<{{arrived.Name}}> incoming, CancellationToken cancellationToken) =>
                        handler.Handle(new({{string.Join(", ", arguments)}}), cancellationToken);
                }
                """
            )
        );
        Tests(files, command, arrived);
        return Reference(files, arrived, module.Presentation, module.IntegrationTests);
    }

    /// <summary>Lets projects of a module see the contracts of the one that publishes.</summary>
    public static bool Reference(Workspace files, IntegrationEvent arrived, params string[] projects)
    {
        var contracts = ModuleGenerator.ProjectFile(arrived.Owner.Contracts);
        return projects
            .Select(project => ModuleGenerator.AddReference(files, ModuleGenerator.ProjectFile(project), contracts))
            .ToList()
            .Contains(true);
    }

    /// <summary>A test's own envelope: what the relay would have written.</summary>
    public static string Envelope(string message) => $$"""
        private static MessageEnvelope Envelope(TenantId tenant) =>
            new()
            {
                Id = Guid.CreateVersion7().ToString("D"),
                Source = "frappe.test",
                Type = MessageDescriptor.Of(typeof({{message}})).Subject,
                Time = TimeProvider.System.GetUtcNow(),
                TenantId = tenant,
                CorrelationId = Guid.CreateVersion7().ToString("N"),
            };
        """;

    private static string Argument(Field field, IntegrationEvent arrived)
    {
        var same = arrived.Fields.FirstOrDefault(one => string.Equals(one.Name, field.Name, StringComparison.Ordinal));
        if (same is not null && field.Kind == FieldKind.Id && same.Type is "Guid")
            return $"new {field.Type}(incoming.Payload.{field.Name})";
        if (
            same is not null
            && field.Kind == FieldKind.Plain
            && string.Equals(same.Type, field.Type, StringComparison.Ordinal)
        )
            return $"incoming.Payload.{field.Name}";

        throw new InvalidOperationException(
            $"{arrived.Name} carries nothing for the parameter {field.Type} {field.Name}. Add it to the event, or take it out of the command."
        );
    }

    private static void Tests(Workspace files, Message command, IntegrationEvent arrived)
    {
        var (aggregate, module) = (command.Aggregate, command.Module);
        var arrange = arrived.Names(aggregate) ? $"var id = await app.New{aggregate.Name}Async(tenant);" : string.Empty;
        files.Create(
            Path.Combine(module.IntegrationTests, aggregate.Plural, $"{command.Name}On{arrived.Fact}Tests.cs"),
            CodeFile.Write(
                $"Frappe.{module.Name}.IntegrationTests.{aggregate.Plural}",
                [arrived.Namespace, Namespaces.Tenancy, Namespaces.Messaging, Namespaces.Testing],
                $$"""
                [ClassDataSource<{{module.Name}}App>(Shared = SharedType.PerTestSession)]
                public sealed class {{command.Name}}On{{arrived.Fact}}Tests({{module.Name}}App app)
                {
                    [Test]
                    public async Task {{arrived.Fact}}_RunsTheCommandOnce_HoweverOftenItArrives()
                    {
                        var tenant = await app.NewTenantAsync();
                        {{arrange}}
                        var envelope = Envelope(tenant);
                        var arrived = {{arrived.Sample(aggregate, "id.Value")}};

                        await app.Broker.PublishAsync(arrived, envelope);
                        await app.Broker.PublishAsync(arrived, envelope);

                        await FrappeApp.WaitUntilAsync(async () => await HandledAsync(envelope) == 1, "the event is handled");
                        await Assert.That(await app.Broker.DeadLettersAsync("{{arrived.Owner.Schema}}", tenant)).IsEmpty();
                    }

                {{Envelope(arrived.Name)}}

                    private async Task<long> HandledAsync(MessageEnvelope envelope) =>
                        await app.ScalarAsOwnerAsync<long>(
                            $"SELECT count(*) FROM {{module.Schema}}.inbox_messages WHERE message_id = '{envelope.Id}' AND consumer LIKE '%{{arrived.Fact}}Subscriber'"
                        );
                }
                """
            )
        );
    }
}
