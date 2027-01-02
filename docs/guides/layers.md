# Layers

A module is five projects. Put the code in the first row that fits; the build fails when a reference is not allowed.

| Project | Holds | May reference |
| --- | --- | --- |
| Domain | Aggregates, value objects, domain events, errors | Nothing but the platform's domain primitives |
| Application | One folder per use case: the command or query, its handler, its publishers; ports; sagas | Its own Domain, any module's Contracts |
| Contracts | Integration events, asynchronous commands, the facade: public, plain values only | Nothing of the module |
| Infrastructure | The module class, the DbContext, repositories, query services, gateways | Its own layers, any module's Contracts, libraries |
| Presentation | One folder per use case: endpoints, request records, subscribers, jobs, operator commands | Its own layers, any module's Contracts; never EF Core |

The matrix itself is `eng/Directory.Build.targets`. Do not change it without asking.

## How a request travels

1. A trigger (endpoint, subscriber, job, operator command or facade) builds the command. It holds no rule.
2. The pipeline opens the unit of work, sets the tenant and authorizes.
3. The handler loads the aggregate through its port and calls one method of it.
4. The aggregate decides, and raises a domain event.
5. The unit of work saves, writes the outbox and commits. Nobody else saves.

## What a handler takes

Eight dependencies or more in a constructor are a sign for whoever reviews, and not a limit. Ask which are the steps of one
operation, and which serve one rule that could live, and be tested, apart.

- A rule that has its own reason to change, or that two handlers write, gets a class of Application with the name of the
  rule. Copy `BranchCapacity`, in Branches, or `CodeTries`, in Identity.
- What is held, in which order, and what is saved together stays in sight in the handler.
- Never a class that only groups dependencies, or that only passes calls on: the number goes down and nothing else does.

## `ValueTask` or `Task`

- The contracts of the use cases return `ValueTask<T>`: `ICommandHandler`, `IQueryHandler`, the facades and what they lean on
  in Application. An answer that is in memory already costs nothing more.
- A port that always waits for something outside, such as a repository, returns `Task<T>`. So does any new method whose
  signature nobody imposes.
- A `ValueTask` is awaited once, where it is received. To wait for several, or to keep one, turn it into a task once, with
  `AsTask()`.
- Nobody has measured a difference that matters here. Changing a contract asks for that measure first: how many calls end
  without waiting, and the memory and the time of the whole request.

## Where a module ends

- Another module is reached only through its Contracts: an event, a command or its facade.
- There are no foreign keys and no queries across schemas: a module keeps the id, and asks for the rest through
  Contracts.
- A contract carries ids and plain values. Never a typed id or a value object.
- No event and no command carries personal data: it would stay in a broker, a log and every module that read it. A facade
  may answer it, because it answers in memory. Whoever asks uses it and forgets it: ask `IIdentityFacade` for the name of a
  person each time, and keep only their id. What a facade answers of one is marked `[PersonalData]`, and a message that
  reads more than its id while it is written does not build. What a variable took from it before is not seen: whoever reviews looks. Whether a business works is asked the same way, to `IBusinessesFacade`, and
  whether a branch is open, to `IBranchesFacade`: nobody else works it out from its hours.
- A module that others need and that may know none of them asks a port of the platform, and each of them gives an answer.
  Identity makes an account without a code for whoever has a link that was sent to their address: the module that sends
  such links gives an `IAddressProof` with `module.ProvesAddresses<T>()`, and Identity never learns what the link was for.

The example to copy is `tests/Reference/Widgets`.
