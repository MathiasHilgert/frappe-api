# Add an operator command

For what whoever runs the platform does by hand, once in a while, and nobody should reach from outside. If it happens on
a schedule it is [a job](add-a-job.md). If a person of the product does it, it is [an endpoint](add-an-endpoint.md).

There is no generator. [Create the command](create-a-command.md), mark it `[System]`, and add its trigger in Presentation:

```csharp
[OperatorCommand("give-account-back")]
internal sealed class GiveAccountBackCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
```

It runs in the Jobs host, which does not start for it:

```sh
docker compose --file deploy/compose.yaml --profile apps run --rm jobs give-account-back --email ana@example.com --reason "Called on Monday" --by Eva
```

## Rules

- Every command takes `--by` and the name of whoever runs it: the platform refuses one without it, and what the command
  does is theirs.
- Options are always `--name value`. The trigger reads them with `RequestValidator`, so every wrong one is told at once;
  only a missing `--by` is told before, and alone.
- The process ends with 0 when it was done, and with 1 and the code of the error when it was not.
- The log names the command and never its options: they may name a person.
- What it does to a person is written down, with the reason and who did it.
- It runs in no tenant, as the platform itself.

Copy `GiveAccountBack`, in `src/Modules/Identity`.
