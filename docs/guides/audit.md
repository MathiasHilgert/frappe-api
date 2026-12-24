# The audit

Who did what, when and to what. The platform writes it by itself, in the transaction of each change: a module only says what
must not be kept, and why ([Change the schema](../recipes/change-the-schema.md#what-the-audit-will-keep-of-it)). Nobody edits
it: the application adds entries, and only the role `frappe_auditor`, whose connection the Jobs host alone has, reads those of
everybody.

## Who sees what

| Who | How | Sees |
| --- | --- | --- |
| Somebody of a business | `GET /v1/businesses/{id}/audit-entries` | What their permissions show, of that business |
| Whoever runs the platform | The commands below | Everything, also the address and what is of no business |

| Permission | Shows |
| --- | --- |
| `audit.entry.view` | Who changed what, and when |
| `audit.entry.view_changes` | From what to what, and why. Each kind of thing also asks for the permission that shows it |
| `audit.entry.view_access` | Sessions, delicate reads and refusals |

What somebody may not see of an entry is hidden and never missing: the entry is there. Reading it leaves an entry too, one for
each list whatever its pages are. Each run of a command is one look, also when it goes on from another.

## How long it is kept

| Setting | Default | Keeps |
| --- | --- | --- |
| `Audit:Retention:Activity` | 730 days | Changes and delicate reads |
| `Audit:Retention:Access` | 365 days | Sessions and refusals |
| `Audit:Retention:Address` | 90 days | The address of everything: a week less than its entry, at least |
| `Audit:Retention:Device` | 365 days | The device of everything: no longer than its entry |

They are the same for every business, thirty days at least, thirty-seven for the first two, and the privacy policy says the last two. No host starts with an address
or a device that outlives its entry: only the entry says whose it is, and erasing somebody would leave it behind. What is kept ends by
whole periods, a week of addresses or a month of the rest, so it lasts up to one period more. A job does it every hour: a
period that is over is written down first, and goes in the next run, with `audit.period.purged`. A shorter setting ends what is
over by it, and nothing brings it back: an hour is what there is to put a wrong one right.

The same job makes room for three months ahead. An entry that finds no room is kept all the same, apart, and ends in
two runs as any other.

A rotated key of personal data reaches the audit too: `platform.reencrypt_personal_data` protects what is there with the
current one. The old one may be retired once that job succeeds and two days have passed: what repeats waits that long at most
to be told, encrypted with the key it was written with.

## When it is not well

| Alert | Says | Do |
| --- | --- | --- |
| `FrappeAuditEntriesLost` | Something happened and its entry was lost: a refusal, a failure to come in, or how many times | Look at the log of the audit in the hosts, and at PostgreSQL and Valkey. What was lost is not written again: say it to whoever trusts the audit |
| `FrappeAuditLate` | `purge`: a period is over and has not gone for a day. `room`: there is none for the month to come | Look for a query that never ends on `platform.audit_entries`: a period waits for it |

`frappe.audit.store.size` and `frappe.audit.store.oldest` say what it takes and how far back it goes.

## What whoever runs the platform does with it

They run in the Jobs host ([how](../recipes/add-an-operator-command.md)). Every one says who and why, and is in the audit.

| To | Run |
| --- | --- |
| See the audit of a business | `show-audit --tenant <id>` |
| See what is of none: accounts, sessions, these commands | `show-platform-audit` |
| Empty it of what is personal of somebody | `erase-from-audit --actor-type person --actor-id <id>` |

- The two that show take `--from`, `--to`, `--actor-type`, `--actor-id`, `--target-type`, `--target-id`, `--action`, `--kind`
  (`change`, `read`, `denied`, `session`), `--result` (`success`, `failure`, `denied`), `--operation` and `--limit`. Each
  entry is a line of JSON, and the last line says how to go on when there is more. It shows twenty things of each at most, and
  `targetCount` says how many there were: `--entry <id>` shows up to a thousand.
- A business finds in its audit that the support of the platform looked, and is told with `audit.trail.inspected`. It is not
  told who, nor why.
- Erasing somebody takes their name, their reasons and where they were from. What they did stays, with their id, and so does
  what somebody nobody knew tried on their account, without where it was from. What each module keeps of them is for that
  module.
- Erase somebody once their account can do nothing more, or what they do meanwhile stays. The reasons others wrote stay too: name
  nobody in `--reason`, but with an id.
- What a command shows goes to the standard output, and the logs to the other one: `show-audit ... | jq .action`.
