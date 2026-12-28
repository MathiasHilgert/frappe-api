# Add a job

```sh
just new job Orders ExpireOrders --aggregate Order --schedule "0 0 3 * * ?"
```

The schedule is a Quartz cron expression, in UTC. The job runs once per active tenant, each in its own transaction, so
one tenant that fails stops nobody else. It comes with its command, its handler and a test on two tenants.

## Then

1. Say which ones are due: the period in the handler and the filter in the repository.
2. Write the rule of the change in the aggregate, with its test.
3. [Add the migration](change-the-schema.md), with the index the filter needs.
4. Run `just check`.

## Rules

- It visits the active tenants. One that only tidies what is kept says `[PerTenant(IncludesClosed = true)]`, and visits
  the ones that are closed, suspended or archived too.
- Count from `AsOf`, the tick that asked, and not from the current time: a tick that repeats does the same.
- Work in batches. What is left waits for the next tick.
- What a job did must take the row out of the filter, or it is done again every day.
- A job about the platform and not about a tenant is `[Global]`, and sees no business data. Copy `RecordHeartbeatJob`,
  in `tests/Reference/Widgets`.
- A global job that finds something due in a business does not do it: it sends that business a message with
  `IMessageSender.SendTo`, and the subscriber does it inside, with its audit and its events. What is due is read from a
  table of no business, by an index of dates. The same thing may be asked twice, so the handler checks again.
